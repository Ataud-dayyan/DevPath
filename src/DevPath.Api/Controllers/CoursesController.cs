using DevPath.Api.Extensions;
using DevPath.Core.Domain;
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
[Route("api/v1/courses")]
public class CoursesController(DevPathDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<CourseSummaryDto>>> GetAll(
        [FromQuery] string? q = null,
        [FromQuery] string? technology = null,
        [FromQuery] Guid? categoryId = null,
        [FromQuery] CourseStatus? status = null,
        [FromQuery] bool includeArchived = false,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.Courses
            .AsNoTracking()
            .Where(c => c.UserId == userId);

        if (!includeArchived) query = query.Where(c => !c.IsArchived);
        if (!string.IsNullOrWhiteSpace(technology))
            query = query.Where(c => c.Technology.ToLower() == technology.Trim().ToLower());
        if (categoryId.HasValue) query = query.Where(c => c.CategoryId == categoryId.Value);
        if (status.HasValue) query = query.Where(c => c.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(c => c.Title.ToLower().Contains(term) ||
                                     c.Description.ToLower().Contains(term) ||
                                     c.Technology.ToLower().Contains(term));
        }

        // Lean SQL projection: fetches only IDs & counts instead of full notes/markdown
        var courses = await query
            .OrderBy(c => c.CreatedAtUtc)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Description,
                c.CategoryId,
                CategoryName = c.Category != null ? c.Category.Name : null,
                c.Difficulty,
                c.Technology,
                c.LearningObjectivesJson,
                c.Prerequisites,
                c.EstimatedHours,
                c.Status,
                c.IsArchived,
                c.StartDateUtc,
                c.CompletionDateUtc,
                c.UpdatedAtUtc,
                Modules = c.Modules.Select(m => new
                {
                    m.IsRequired,
                    Topics = m.Topics.Select(t => new
                    {
                        t.Id,
                        t.IsRequired,
                        t.EstimatedMinutes,
                        LessonIds = t.Lessons.Select(l => l.Id).ToList()
                    }).ToList()
                }).ToList()
            })
            .ToListAsync(ct);

        var enrolledCourseIds = await db.CourseEnrolments
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => e.CourseId)
            .ToHashSetAsync(ct);

        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        var completedLessons = await db.LessonCompletions
            .AsNoTracking()
            .Where(lc => lc.UserId == userId)
            .Select(lc => lc.LessonId)
            .ToHashSetAsync(ct);

        var result = courses.Select(c =>
        {
            var topics = c.Modules.SelectMany(m => m.Topics).ToList();
            var lessonIds = topics.SelectMany(t => t.LessonIds).ToList();
            var completedLessonCount = lessonIds.Count(lid => completedLessons.Contains(lid));
            var masteredTopics = topics.Count(t => comps.TryGetValue(t.Id, out var tc) && tc.EffectiveStage == CompetencyStage.Mastered);
            var liteModules = c.Modules.Select(m => new LearningPathsController.ModuleTopicLite(
                m.IsRequired, m.Topics.Select(t => new LearningPathsController.TopicLite(t.Id, t.IsRequired)).ToList()));
            var progress = LearningPathsController.ComputeCourseProgress(c.Status, liteModules, comps);
            var computedHours = topics.Count > 0 ? Math.Round(topics.Sum(t => t.EstimatedMinutes) / 60.0, 1) : c.EstimatedHours;

            return new CourseSummaryDto(
                c.Id, c.Title, c.Description, c.CategoryId, c.CategoryName,
                c.Difficulty, c.Technology, JsonHelpers.DeserializeStringList(c.LearningObjectivesJson),
                c.Prerequisites, computedHours, c.Status, enrolledCourseIds.Contains(c.Id), c.IsArchived,
                c.StartDateUtc, c.CompletionDateUtc, c.Modules.Count, topics.Count,
                completedLessonCount, lessonIds.Count, masteredTopics, progress, c.UpdatedAtUtc);
        }).ToList();

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CourseDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        // Lean SQL projection: counts exercises & assessments in SQL without downloading markdown/starter code
        var course = await db.Courses
            .AsNoTracking()
            .Where(c => c.Id == id && c.UserId == userId)
            .Select(c => new
            {
                c.Id,
                c.Title,
                c.Description,
                c.CategoryId,
                CategoryName = c.Category != null ? c.Category.Name : null,
                c.Difficulty,
                c.Technology,
                c.LearningObjectivesJson,
                c.Prerequisites,
                c.EstimatedHours,
                c.Status,
                c.IsArchived,
                c.StartDateUtc,
                c.CompletionDateUtc,
                c.PersonalNotes,
                c.DefaultMasteryRulesJson,
                c.CreatedAtUtc,
                c.UpdatedAtUtc,
                Resources = c.Resources.Select(r => new LearningResourceDto(
                    r.Id, r.CourseId, r.TopicId, r.LessonId, r.Title, r.Provider, r.Url, r.ResourceType, r.RecommendationReason, r.IsRequired)).ToList(),
                Modules = c.Modules.OrderBy(m => m.SortOrder).Select(m => new
                {
                    m.Id,
                    m.Title,
                    m.Description,
                    m.LearningObjectivesJson,
                    m.Difficulty,
                    m.EstimatedMinutes,
                    m.SortOrder,
                    m.IsRequired,
                    m.Notes,
                    Topics = m.Topics.OrderBy(t => t.SortOrder).Select(t => new
                    {
                        t.Id,
                        t.Title,
                        t.Description,
                        t.Difficulty,
                        t.Tier,
                        t.EstimatedMinutes,
                        t.SortOrder,
                        t.IsRequired,
                        t.MasteryRulesJson,
                        LessonIds = t.Lessons.Select(l => l.Id).ToList(),
                        CodingExerciseCount = t.CodingExercises.Count(),
                        AssessmentCount = t.Assessments.Count()
                    }).ToList()
                }).ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Course not found.");

        var topicIds = course.Modules.SelectMany(m => m.Topics).Select(t => t.Id).ToList();
        var isEnrolled = await db.CourseEnrolments.AnyAsync(e => e.UserId == userId && e.CourseId == id, ct);
        var comps = topicIds.Count == 0
            ? new Dictionary<Guid, TopicCompetency>()
            : await db.TopicCompetencies
                .AsNoTracking()
                .Where(tc => tc.UserId == userId && topicIds.Contains(tc.TopicId))
                .ToDictionaryAsync(tc => tc.TopicId, ct);

        var completedLessons = topicIds.Count == 0
            ? new HashSet<Guid>()
            : await db.LessonCompletions
                .AsNoTracking()
                .Where(lc => lc.UserId == userId && topicIds.Contains(lc.Lesson.TopicId))
                .Select(lc => lc.LessonId)
                .ToHashSetAsync(ct);

        var moduleDtos = course.Modules.Select(m =>
        {
            var topicDtos = m.Topics.Select(t =>
            {
                comps.TryGetValue(t.Id, out var tc);
                var rules = MasteryEvaluator.ResolveRules(t.MasteryRulesJson, course.DefaultMasteryRulesJson);
                var doneLessons = t.LessonIds.Count(lid => completedLessons.Contains(lid));
                var eval = tc is not null
                    ? MasteryEvaluator.Evaluate(tc, rules, doneLessons > 0)
                    : null;

                return new TopicSummaryDto(
                    t.Id, m.Id, m.Title, course.Id, course.Title, t.Title, t.Description,
                    t.Difficulty, t.Tier, t.EstimatedMinutes, t.SortOrder, t.IsRequired,
                    t.LessonIds.Count, doneLessons,
                    t.CodingExerciseCount, t.AssessmentCount,
                    eval?.EffectiveStage ?? CompetencyStage.NotStarted,
                    eval?.ComputedStage ?? CompetencyStage.NotStarted,
                    eval?.HasManualOverride ?? false,
                    eval?.CompletionPercent ?? 0.0);
            }).ToList();

            var masteredInMod = topicDtos.Count(t => t.EffectiveStage == CompetencyStage.Mastered);
            var modProg = topicDtos.Count == 0 ? 0.0 : Math.Round(topicDtos.Average(t => t.MasteryCompletionPercent), 1);

            return new ModuleSummaryDto(
                m.Id, course.Id, m.Title, m.Description, JsonHelpers.DeserializeStringList(m.LearningObjectivesJson),
                m.Difficulty, m.EstimatedMinutes, m.SortOrder, m.IsRequired, m.Notes,
                topicDtos.Count, masteredInMod, modProg, topicDtos);
        }).ToList();

        var allTopics = course.Modules.SelectMany(m => m.Topics).ToList();
        var computedHours = allTopics.Count > 0 ? Math.Round(allTopics.Sum(t => t.EstimatedMinutes) / 60.0, 1) : course.EstimatedHours;
        var liteModules = course.Modules.Select(m => new LearningPathsController.ModuleTopicLite(
            m.IsRequired, m.Topics.Select(t => new LearningPathsController.TopicLite(t.Id, t.IsRequired)).ToList()));

        return Ok(new CourseDetailDto(
            course.Id, course.Title, course.Description, course.CategoryId, course.CategoryName,
            course.Difficulty, course.Technology, JsonHelpers.DeserializeStringList(course.LearningObjectivesJson),
            course.Prerequisites, computedHours, course.Status, isEnrolled, course.IsArchived,
            course.StartDateUtc, course.CompletionDateUtc, course.PersonalNotes,
            MasteryEvaluator.ResolveRules(null, course.DefaultMasteryRulesJson),
            LearningPathsController.ComputeCourseProgress(course.Status, liteModules, comps),
            moduleDtos, course.Resources, course.CreatedAtUtc, course.UpdatedAtUtc));
    }

    [HttpPost]
    public async Task<ActionResult<CourseDetailDto>> Create([FromBody] CreateCourseRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var course = new Course
        {
            UserId = userId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            CategoryId = req.CategoryId,
            Difficulty = req.Difficulty,
            Technology = req.Technology?.Trim() ?? string.Empty,
            LearningObjectivesJson = JsonHelpers.Serialize(req.LearningObjectives ?? []),
            Prerequisites = req.Prerequisites?.Trim() ?? string.Empty,
            EstimatedHours = req.EstimatedHours,
            Status = CourseStatus.Active,
            StartDateUtc = DateTime.UtcNow,
            PersonalNotes = req.PersonalNotes?.Trim() ?? string.Empty,
            DefaultMasteryRulesJson = req.DefaultMasteryRules is not null ? JsonHelpers.Serialize(req.DefaultMasteryRules) : string.Empty
        };

        db.Courses.Add(course);
        db.CourseEnrolments.Add(new CourseEnrolment
        {
            UserId = userId,
            Course = course,
            Status = CourseStatus.Active,
            EnrolledAtUtc = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);
        var detail = await GetById(course.Id, ct);
        return Created($"/api/v1/courses/{course.Id}", (detail.Result as OkObjectResult)?.Value ?? detail.Value);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CourseDetailDto>> Update(Guid id, [FromBody] UpdateCourseRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Course not found.");

        course.Title = req.Title.Trim();
        course.Description = req.Description?.Trim() ?? string.Empty;
        course.CategoryId = req.CategoryId;
        course.Difficulty = req.Difficulty;
        course.Technology = req.Technology?.Trim() ?? string.Empty;
        course.LearningObjectivesJson = JsonHelpers.Serialize(req.LearningObjectives ?? []);
        course.Prerequisites = req.Prerequisites?.Trim() ?? string.Empty;
        course.EstimatedHours = req.EstimatedHours;
        course.Status = req.Status;
        course.PersonalNotes = req.PersonalNotes?.Trim() ?? string.Empty;
        course.IsArchived = req.IsArchived;
        if (req.DefaultMasteryRules is not null)
            course.DefaultMasteryRulesJson = JsonHelpers.Serialize(req.DefaultMasteryRules);

        if (req.Status == CourseStatus.Active && course.StartDateUtc is null)
            course.StartDateUtc = DateTime.UtcNow;
        if (req.Status == CourseStatus.Completed && course.CompletionDateUtc is null)
            course.CompletionDateUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return await GetById(id, ct);
    }

    [HttpPost("{id:guid}/enrol")]
    public async Task<ActionResult<CourseDetailDto>> Enrol(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Course not found.");

        var enrolment = await db.CourseEnrolments.FirstOrDefaultAsync(e => e.UserId == userId && e.CourseId == id, ct);
        if (enrolment is null)
        {
            db.CourseEnrolments.Add(new CourseEnrolment
            {
                UserId = userId,
                CourseId = id,
                Status = CourseStatus.Active,
                EnrolledAtUtc = DateTime.UtcNow
            });
        }
        else
        {
            enrolment.Status = CourseStatus.Active;
        }

        if (course.Status is CourseStatus.NotStarted or CourseStatus.Paused)
        {
            course.Status = CourseStatus.Active;
            course.StartDateUtc ??= DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return await GetById(id, ct);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<CourseDetailDto>> UpdateStatus(Guid id, [FromBody] UpdateCourseStatusRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Course not found.");

        course.Status = req.Status;
        course.IsArchived = req.Status == CourseStatus.Archived;
        if (req.Status == CourseStatus.Active) course.StartDateUtc ??= DateTime.UtcNow;
        if (req.Status == CourseStatus.Completed) course.CompletionDateUtc = DateTime.UtcNow;

        var enrolment = await db.CourseEnrolments.FirstOrDefaultAsync(e => e.UserId == userId && e.CourseId == id, ct);
        if (enrolment is not null)
        {
            enrolment.Status = req.Status;
            if (req.Status == CourseStatus.Completed) enrolment.CompletedAtUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return await GetById(id, ct);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var course = await db.Courses.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Course not found.");

        db.Courses.Remove(course);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
