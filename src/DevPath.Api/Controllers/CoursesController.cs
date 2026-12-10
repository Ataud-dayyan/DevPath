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
            .Include(c => c.Category)
            .Include(c => c.Modules).ThenInclude(m => m.Topics).ThenInclude(t => t.Lessons)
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

        var courses = await query.OrderBy(c => c.CreatedAtUtc).ToListAsync(ct);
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
            var lessons = topics.SelectMany(t => t.Lessons).ToList();
            var completedLessonCount = lessons.Count(l => completedLessons.Contains(l.Id));
            var masteredTopics = topics.Count(t => comps.TryGetValue(t.Id, out var tc) && tc.EffectiveStage == CompetencyStage.Mastered);
            var progress = LearningPathsController.ComputeCourseProgress(c, comps);
            var computedHours = topics.Count > 0 ? Math.Round(topics.Sum(t => t.EstimatedMinutes) / 60.0, 1) : c.EstimatedHours;

            return new CourseSummaryDto(
                c.Id, c.Title, c.Description, c.CategoryId, c.Category?.Name,
                c.Difficulty, c.Technology, JsonHelpers.DeserializeStringList(c.LearningObjectivesJson),
                c.Prerequisites, computedHours, c.Status, enrolledCourseIds.Contains(c.Id), c.IsArchived,
                c.StartDateUtc, c.CompletionDateUtc, c.Modules.Count, topics.Count,
                completedLessonCount, lessons.Count, masteredTopics, progress, c.UpdatedAtUtc);
        }).ToList();

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CourseDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var course = await db.Courses
            .AsNoTracking()
            .Include(c => c.Category)
            .Include(c => c.Resources)
            .Include(c => c.Modules).ThenInclude(m => m.Topics).ThenInclude(t => t.Lessons)
            .Include(c => c.Modules).ThenInclude(m => m.Topics).ThenInclude(t => t.CodingExercises)
            .Include(c => c.Modules).ThenInclude(m => m.Topics).ThenInclude(t => t.Assessments)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Course not found.");

        var isEnrolled = await db.CourseEnrolments.AnyAsync(e => e.UserId == userId && e.CourseId == id, ct);
        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        var completedLessons = await db.LessonCompletions
            .AsNoTracking()
            .Where(lc => lc.UserId == userId)
            .Select(lc => lc.LessonId)
            .ToHashSetAsync(ct);

        var moduleDtos = course.Modules
            .OrderBy(m => m.SortOrder)
            .Select(m =>
            {
                var topicDtos = m.Topics
                    .OrderBy(t => t.SortOrder)
                    .Select(t =>
                    {
                        comps.TryGetValue(t.Id, out var tc);
                        var rules = MasteryEvaluator.ResolveRules(t.MasteryRulesJson, course.DefaultMasteryRulesJson);
                        var eval = tc is not null
                            ? MasteryEvaluator.Evaluate(tc, rules, t.Lessons.Any(l => completedLessons.Contains(l.Id)))
                            : null;

                        return new TopicSummaryDto(
                            t.Id, m.Id, m.Title, course.Id, course.Title, t.Title, t.Description,
                            t.Difficulty, t.Tier, t.EstimatedMinutes, t.SortOrder, t.IsRequired,
                            t.Lessons.Count, t.Lessons.Count(l => completedLessons.Contains(l.Id)),
                            t.CodingExercises.Count, t.Assessments.Count,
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

        var resources = course.Resources
            .Select(r => new LearningResourceDto(r.Id, r.CourseId, r.TopicId, r.LessonId, r.Title, r.Provider, r.Url, r.ResourceType, r.RecommendationReason, r.IsRequired))
            .ToList();

        var allTopics = course.Modules.SelectMany(m => m.Topics).ToList();
        var computedHours = allTopics.Count > 0 ? Math.Round(allTopics.Sum(t => t.EstimatedMinutes) / 60.0, 1) : course.EstimatedHours;

        return Ok(new CourseDetailDto(
            course.Id, course.Title, course.Description, course.CategoryId, course.Category?.Name,
            course.Difficulty, course.Technology, JsonHelpers.DeserializeStringList(course.LearningObjectivesJson),
            course.Prerequisites, computedHours, course.Status, isEnrolled, course.IsArchived,
            course.StartDateUtc, course.CompletionDateUtc, course.PersonalNotes,
            MasteryEvaluator.ResolveRules(null, course.DefaultMasteryRulesJson),
            LearningPathsController.ComputeCourseProgress(course, comps),
            moduleDtos, resources, course.CreatedAtUtc, course.UpdatedAtUtc));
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
