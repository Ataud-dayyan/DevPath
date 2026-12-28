using DevPath.Api.Extensions;
using DevPath.Api.Middleware;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/learning-paths")]
public class LearningPathsController(DevPathDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<LearningPathSummaryDto>>> GetAll([FromQuery] bool includeArchived = false, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var paths = await db.LearningPaths
            .AsNoTracking()
            .Where(p => p.UserId == userId && (includeArchived || !p.IsArchived))
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Description,
                p.TargetDiscipline,
                p.EstimatedHours,
                p.CompletionCriteria,
                p.IsArchived,
                p.CreatedAtUtc,
                Courses = p.PathCourses.Select(pc => new
                {
                    pc.IsRequired,
                    CourseStatus = pc.Course.Status,
                    Modules = pc.Course.Modules.Select(m => new ModuleTopicLite(
                        m.IsRequired,
                        m.Topics.Select(t => new TopicLite(t.Id, t.IsRequired)).ToList()
                    )).ToList()
                }).ToList()
            })
            .ToListAsync(ct);

        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        var result = paths.Select(p =>
        {
            var requiredLinks = p.Courses.Where(pc => pc.IsRequired).ToList();
            var targetLinks = requiredLinks.Count > 0 ? requiredLinks : p.Courses;

            var courseProgressList = targetLinks.Select(l => ComputeCourseProgress(l.CourseStatus, l.Modules, comps)).ToList();
            var avgProgress = courseProgressList.Count == 0 ? 0.0 : Math.Round(courseProgressList.Average(), 1);
            var completedRequired = requiredLinks.Count(l =>
                l.CourseStatus == CourseStatus.Completed || ComputeCourseProgress(l.CourseStatus, l.Modules, comps) >= 100.0);

            return new LearningPathSummaryDto(
                p.Id, p.Title, p.Description, p.TargetDiscipline, p.EstimatedHours, p.CompletionCriteria,
                p.IsArchived, p.Courses.Count, requiredLinks.Count, completedRequired, avgProgress, p.CreatedAtUtc);
        }).ToList();

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LearningPathDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var path = await db.LearningPaths
            .AsNoTracking()
            .Where(p => p.Id == id && p.UserId == userId)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Description,
                p.TargetDiscipline,
                p.EstimatedHours,
                p.CompletionCriteria,
                p.IsArchived,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                Courses = p.PathCourses
                    .OrderBy(pc => pc.SortOrder)
                    .Select(pc => new
                    {
                        pc.Id,
                        pc.CourseId,
                        CourseTitle = pc.Course.Title,
                        CourseTechnology = pc.Course.Technology,
                        CourseDifficulty = pc.Course.Difficulty,
                        CourseStatus = pc.Course.Status,
                        CourseEstimatedHours = pc.Course.EstimatedHours,
                        pc.SortOrder,
                        pc.IsRequired,
                        pc.PrerequisiteCourseId,
                        PrereqTitle = pc.PrerequisiteCourse != null ? pc.PrerequisiteCourse.Title : null,
                        Modules = pc.Course.Modules.Select(m => new ModuleTopicLite(
                            m.IsRequired,
                            m.Topics.Select(t => new TopicLite(t.Id, t.IsRequired)).ToList()
                        )).ToList()
                    }).ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Learning path not found.");

        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        var items = path.Courses
            .Select(pc =>
            {
                var topics = pc.Modules.SelectMany(m => m.Topics).ToList();
                var mastered = topics.Count(t => comps.TryGetValue(t.Id, out var c) && c.EffectiveStage == CompetencyStage.Mastered);
                var progress = ComputeCourseProgress(pc.CourseStatus, pc.Modules, comps);
                return new LearningPathCourseItemDto(
                    pc.Id, pc.CourseId, pc.CourseTitle, pc.CourseTechnology, pc.CourseDifficulty,
                    pc.CourseStatus, pc.CourseEstimatedHours, pc.SortOrder, pc.IsRequired,
                    pc.PrerequisiteCourseId, pc.PrereqTitle, progress, mastered, topics.Count);
            }).ToList();

        var requiredItems = items.Where(i => i.IsRequired).ToList();
        var progressSource = requiredItems.Count > 0 ? requiredItems : items;
        var pathProgress = progressSource.Count == 0 ? 0.0 : Math.Round(progressSource.Average(i => i.CourseProgressPercent), 1);

        return Ok(new LearningPathDetailDto(
            path.Id, path.Title, path.Description, path.TargetDiscipline, path.EstimatedHours,
            path.CompletionCriteria, path.IsArchived, pathProgress, items, path.CreatedAtUtc, path.UpdatedAtUtc));
    }

    [HttpPost]
    public async Task<ActionResult<LearningPathDetailDto>> Create([FromBody] CreateLearningPathRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var path = new LearningPath
        {
            UserId = userId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            TargetDiscipline = req.TargetDiscipline?.Trim() ?? string.Empty,
            EstimatedHours = req.EstimatedHours,
            CompletionCriteria = string.IsNullOrWhiteSpace(req.CompletionCriteria)
                ? "Complete all required courses and verify core topic mastery."
                : req.CompletionCriteria.Trim()
        };
        db.LearningPaths.Add(path);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/learning-paths/{path.Id}", new LearningPathDetailDto(
            path.Id, path.Title, path.Description, path.TargetDiscipline, path.EstimatedHours,
            path.CompletionCriteria, path.IsArchived, 0, [], path.CreatedAtUtc, path.UpdatedAtUtc));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LearningPathDetailDto>> Update(Guid id, [FromBody] UpdateLearningPathRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var path = await db.LearningPaths.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Learning path not found.");

        path.Title = req.Title.Trim();
        path.Description = req.Description?.Trim() ?? string.Empty;
        path.TargetDiscipline = req.TargetDiscipline?.Trim() ?? string.Empty;
        path.EstimatedHours = req.EstimatedHours;
        path.CompletionCriteria = req.CompletionCriteria?.Trim() ?? path.CompletionCriteria;
        path.IsArchived = req.IsArchived;
        await db.SaveChangesAsync(ct);

        return await GetById(id, ct);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var path = await db.LearningPaths.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Learning path not found.");

        db.LearningPaths.Remove(path);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/courses")]
    public async Task<ActionResult<LearningPathDetailDto>> AttachCourse(Guid id, [FromBody] AttachCourseToPathRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var path = await db.LearningPaths.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Learning path not found.");

        var courseExists = await db.Courses.AnyAsync(c => c.Id == req.CourseId && c.UserId == userId, ct);
        if (!courseExists) throw new KeyNotFoundException("Course not found.");

        if (req.PrerequisiteCourseId.HasValue)
        {
            if (req.PrerequisiteCourseId == req.CourseId)
                throw new DomainException("A course cannot be a prerequisite of itself.");
            var ownsPrereq = await db.Courses.AnyAsync(c => c.Id == req.PrerequisiteCourseId.Value && c.UserId == userId, ct);
            if (!ownsPrereq) throw new KeyNotFoundException("Prerequisite course not found.");
        }

        var existing = await db.LearningPathCourses
            .FirstOrDefaultAsync(lpc => lpc.LearningPathId == id && lpc.CourseId == req.CourseId, ct);

        if (existing is not null)
        {
            existing.SortOrder = req.SortOrder;
            existing.IsRequired = req.IsRequired;
            existing.PrerequisiteCourseId = req.PrerequisiteCourseId;
        }
        else
        {
            var nextOrder = req.SortOrder > 0
                ? req.SortOrder
                : (await db.LearningPathCourses.Where(l => l.LearningPathId == id).MaxAsync(l => (int?)l.SortOrder, ct) ?? 0) + 1;

            db.LearningPathCourses.Add(new LearningPathCourse
            {
                LearningPathId = path.Id,
                CourseId = req.CourseId,
                SortOrder = nextOrder,
                IsRequired = req.IsRequired,
                PrerequisiteCourseId = req.PrerequisiteCourseId
            });
        }

        await db.SaveChangesAsync(ct);
        return await GetById(id, ct);
    }

    [HttpPut("{id:guid}/courses/reorder")]
    public async Task<ActionResult<LearningPathDetailDto>> ReorderCourses(Guid id, [FromBody] List<ReorderItem> items, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.LearningPaths.AnyAsync(p => p.Id == id && p.UserId == userId, ct))
            throw new KeyNotFoundException("Learning path not found.");

        var links = await db.LearningPathCourses.Where(l => l.LearningPathId == id).ToListAsync(ct);
        foreach (var item in items)
        {
            var link = links.FirstOrDefault(l => l.Id == item.Id || l.CourseId == item.Id);
            if (link is not null) link.SortOrder = item.SortOrder;
        }
        await db.SaveChangesAsync(ct);
        return await GetById(id, ct);
    }

    [HttpDelete("{id:guid}/courses/{courseId:guid}")]
    public async Task<IActionResult> DetachCourse(Guid id, Guid courseId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var link = await db.LearningPathCourses
            .Include(l => l.LearningPath)
            .FirstOrDefaultAsync(l => l.LearningPathId == id && l.CourseId == courseId && l.LearningPath.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Course link not found in this learning path.");

        db.LearningPathCourses.Remove(link);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    internal record TopicLite(Guid Id, bool IsRequired);
    internal record ModuleTopicLite(bool IsRequired, List<TopicLite> Topics);

    internal static double ComputeCourseProgress(Course course, Dictionary<Guid, TopicCompetency> comps) =>
        ComputeCourseProgress(
            course.Status,
            course.Modules.Select(m => new ModuleTopicLite(m.IsRequired, m.Topics.Select(t => new TopicLite(t.Id, t.IsRequired)).ToList())),
            comps);

    internal static double ComputeCourseProgress(CourseStatus status, IEnumerable<ModuleTopicLite> modules, Dictionary<Guid, TopicCompetency> comps)
    {
        var modList = modules.ToList();
        var requiredModules = modList.Where(m => m.IsRequired).ToList();
        var targetModules = requiredModules.Count > 0 ? requiredModules : modList;
        var topics = targetModules.SelectMany(m => m.Topics).Where(t => t.IsRequired).ToList();
        if (topics.Count == 0) topics = targetModules.SelectMany(m => m.Topics).ToList();
        if (topics.Count == 0) return status == CourseStatus.Completed ? 100.0 : 0.0;

        double sum = 0;
        foreach (var topic in topics)
        {
            if (!comps.TryGetValue(topic.Id, out var c)) continue;
            sum += c.EffectiveStage switch
            {
                CompetencyStage.Mastered => 100.0,
                CompetencyStage.Proficient => 80.0,
                CompetencyStage.AssessmentPending => 60.0,
                CompetencyStage.NeedsRevision => 45.0,
                CompetencyStage.Practising => 40.0,
                CompetencyStage.Learning => 20.0,
                _ => 0.0
            };
        }
        return Math.Round(sum / topics.Count, 1);
    }
}
