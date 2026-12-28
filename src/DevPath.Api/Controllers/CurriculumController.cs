using DevPath.Api.Extensions;
using DevPath.Api.Middleware;
using DevPath.Core.Domain;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public class CurriculumController(
    DevPathDbContext db,
    CompetencyService competencyService,
    CurriculumSeedService seeder,
    IWebHostEnvironment env) : ControllerBase
{
    [HttpPost("curriculum/sync-starter-content")]
    public async Task<ActionResult<object>> SyncStarterContent(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var candidates = new[]
        {
            Path.Combine(env.ContentRootPath, "content", "seed"),
            Path.Combine(env.ContentRootPath, "..", "..", "content", "seed"),
            Path.Combine(AppContext.BaseDirectory, "content", "seed")
        };
        var seedDir = candidates.Select(Path.GetFullPath).FirstOrDefault(Directory.Exists);
        if (seedDir is null)
            return Ok(new { addedTopics = 0, addedQuestions = 0 });

        var syncResult = await seeder.SyncMissingStarterTopicsForUserAsync(userId, seedDir, ct);
        return Ok(new { addedTopics = syncResult.AddedTopics, addedQuestions = syncResult.AddedQuestions });
    }
    // --- MODULES ---
    [HttpPost("modules")]
    public async Task<ActionResult<ModuleSummaryDto>> CreateModule([FromBody] CreateModuleRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var ownsCourse = await db.Courses.AnyAsync(c => c.Id == req.CourseId && c.UserId == userId, ct);
        if (!ownsCourse) throw new KeyNotFoundException("Course not found.");

        var nextOrder = req.SortOrder > 0
            ? req.SortOrder
            : (await db.Modules.Where(m => m.CourseId == req.CourseId).MaxAsync(m => (int?)m.SortOrder, ct) ?? 0) + 1;

        var module = new Module
        {
            CourseId = req.CourseId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            LearningObjectivesJson = JsonHelpers.Serialize(req.LearningObjectives ?? []),
            Difficulty = req.Difficulty,
            EstimatedMinutes = req.EstimatedMinutes,
            SortOrder = nextOrder,
            IsRequired = req.IsRequired,
            Notes = req.Notes?.Trim() ?? string.Empty
        };

        db.Modules.Add(module);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/modules/{module.Id}", new ModuleSummaryDto(
            module.Id, module.CourseId, module.Title, module.Description,
            JsonHelpers.DeserializeStringList(module.LearningObjectivesJson),
            module.Difficulty, module.EstimatedMinutes, module.SortOrder, module.IsRequired,
            module.Notes, 0, 0, 0, []));
    }

    [HttpPut("modules/{id:guid}")]
    public async Task<ActionResult<ModuleSummaryDto>> UpdateModule(Guid id, [FromBody] UpdateModuleRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var module = await db.Modules
            .Include(m => m.Course)
            .Include(m => m.Topics)
            .FirstOrDefaultAsync(m => m.Id == id && m.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Module not found.");

        module.Title = req.Title.Trim();
        module.Description = req.Description?.Trim() ?? string.Empty;
        module.LearningObjectivesJson = JsonHelpers.Serialize(req.LearningObjectives ?? []);
        module.Difficulty = req.Difficulty;
        module.EstimatedMinutes = req.EstimatedMinutes;
        module.SortOrder = req.SortOrder;
        module.IsRequired = req.IsRequired;
        module.Notes = req.Notes?.Trim() ?? string.Empty;

        await db.SaveChangesAsync(ct);
        return Ok(new ModuleSummaryDto(
            module.Id, module.CourseId, module.Title, module.Description,
            JsonHelpers.DeserializeStringList(module.LearningObjectivesJson),
            module.Difficulty, module.EstimatedMinutes, module.SortOrder, module.IsRequired,
            module.Notes, module.Topics.Count, 0, 0, []));
    }

    [HttpPut("courses/{courseId:guid}/modules/reorder")]
    public async Task<IActionResult> ReorderModules(Guid courseId, [FromBody] List<ReorderItem> items, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Courses.AnyAsync(c => c.Id == courseId && c.UserId == userId, ct))
            throw new KeyNotFoundException("Course not found.");

        var modules = await db.Modules.Where(m => m.CourseId == courseId).ToListAsync(ct);
        foreach (var item in items)
        {
            var m = modules.FirstOrDefault(x => x.Id == item.Id);
            if (m is not null) m.SortOrder = item.SortOrder;
        }
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("modules/{id:guid}")]
    public async Task<IActionResult> DeleteModule(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var module = await db.Modules.Include(m => m.Course)
            .FirstOrDefaultAsync(m => m.Id == id && m.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Module not found.");

        db.Modules.Remove(module);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- TOPICS ---
    [HttpGet("topics")]
    public async Task<ActionResult<List<TopicSummaryDto>>> SearchTopics(
        [FromQuery] Guid? courseId = null,
        [FromQuery] Guid? moduleId = null,
        [FromQuery] CompetencyStage? stage = null,
        [FromQuery] string? q = null,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.Topics
            .AsNoTracking()
            .Where(t => t.Module.Course.UserId == userId);

        if (courseId.HasValue) query = query.Where(t => t.Module.CourseId == courseId.Value);
        if (moduleId.HasValue) query = query.Where(t => t.ModuleId == moduleId.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(t => t.Title.ToLower().Contains(term) || t.Description.ToLower().Contains(term));
        }

        var topics = await query
            .OrderBy(t => t.Module.Course.Title)
            .ThenBy(t => t.Module.SortOrder)
            .ThenBy(t => t.SortOrder)
            .Select(t => new
            {
                t.Id,
                t.ModuleId,
                ModuleTitle = t.Module.Title,
                CourseId = t.Module.CourseId,
                CourseTitle = t.Module.Course.Title,
                CourseDefaultRules = t.Module.Course.DefaultMasteryRulesJson,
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
            })
            .ToListAsync(ct);

        var comps = await db.TopicCompetencies.AsNoTracking().Where(c => c.UserId == userId).ToDictionaryAsync(c => c.TopicId, ct);
        var completedLessons = await db.LessonCompletions.AsNoTracking().Where(lc => lc.UserId == userId).Select(lc => lc.LessonId).ToHashSetAsync(ct);

        var items = topics.Select(t =>
        {
            comps.TryGetValue(t.Id, out var tc);
            var rules = MasteryEvaluator.ResolveRules(t.MasteryRulesJson, t.CourseDefaultRules);
            var doneLessonCount = t.LessonIds.Count(id => completedLessons.Contains(id));
            var eval = tc is not null ? MasteryEvaluator.Evaluate(tc, rules, doneLessonCount > 0) : null;
            return new TopicSummaryDto(
                t.Id, t.ModuleId, t.ModuleTitle, t.CourseId, t.CourseTitle,
                t.Title, t.Description, t.Difficulty, t.Tier, t.EstimatedMinutes, t.SortOrder, t.IsRequired,
                t.LessonIds.Count, doneLessonCount,
                t.CodingExerciseCount, t.AssessmentCount,
                eval?.EffectiveStage ?? CompetencyStage.NotStarted,
                eval?.ComputedStage ?? CompetencyStage.NotStarted,
                eval?.HasManualOverride ?? false,
                eval?.CompletionPercent ?? 0.0);
        }).ToList();

        if (stage.HasValue)
            items = items.Where(i => i.EffectiveStage == stage.Value).ToList();

        return Ok(items);
    }

    [HttpGet("topics/{id:guid}")]
    public async Task<ActionResult<TopicDetailDto>> GetTopicById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var topic = await db.Topics
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Module).ThenInclude(m => m.Course)
            .Include(t => t.Lessons).ThenInclude(l => l.Sections)
            .Include(t => t.Lessons).ThenInclude(l => l.Resources)
            .Include(t => t.Resources)
            .Include(t => t.Prerequisites).ThenInclude(p => p.PrerequisiteTopic)
            .Include(t => t.CodingExercises).ThenInclude(e => e.Submissions.Where(s => s.UserId == userId))
            .Include(t => t.Assessments).ThenInclude(a => a.Attempts.Where(at => at.UserId == userId))
            .FirstOrDefaultAsync(t => t.Id == id && t.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Topic not found.");

        var completions = await db.LessonCompletions
            .AsNoTracking()
            .Where(lc => lc.UserId == userId && lc.Lesson.TopicId == id)
            .ToDictionaryAsync(lc => lc.LessonId, lc => lc.CompletedAtUtc, ct);

        // Fetch topic competency + prereq competencies in ONE single read-only query (zero DB writes on GET!)
        var neededCompTopicIds = topic.Prerequisites.Select(p => p.PrerequisiteTopicId).Append(id).Distinct().ToList();
        var compMap = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId && neededCompTopicIds.Contains(tc.TopicId))
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        compMap.TryGetValue(id, out var existingComp);
        var competencyDto = CompetencyService.BuildReadOnlyDto(
            topic, userId, existingComp, completions.Count, topic.Module.Course.DefaultMasteryRulesJson);

        var prereqDtos = topic.Prerequisites.Select(p => new TopicPrerequisiteDto(
            p.PrerequisiteTopicId,
            p.PrerequisiteTopic.Title,
            compMap.TryGetValue(p.PrerequisiteTopicId, out var pc) ? pc.EffectiveStage : CompetencyStage.NotStarted)).ToList();

        // Count assessment questions in SQL without loading full question rows
        var assessmentIds = topic.Assessments.Select(a => a.Id).ToList();
        var questionCounts = assessmentIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.Questions
                .AsNoTracking()
                .Where(q => q.AssessmentId.HasValue && assessmentIds.Contains(q.AssessmentId.Value))
                .GroupBy(q => q.AssessmentId!.Value)
                .Select(g => new { AssessmentId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.AssessmentId, x => x.Count, ct);

        var lessonDtos = topic.Lessons.OrderBy(l => l.SortOrder).Select(l => new LessonDto(
            l.Id, l.TopicId, l.Title, l.LessonType, l.Summary, l.SortOrder, l.EstimatedMinutes, l.ExternalUrl,
            completions.ContainsKey(l.Id), completions.TryGetValue(l.Id, out var dt) ? dt : null,
            l.Sections.OrderBy(s => s.SortOrder).Select(s => new LessonSectionDto(
                s.Id, s.LessonId, s.SortOrder, s.SectionType, s.Title, s.ContentMarkdown,
                s.CodeSnippet, s.CodeLanguage, s.ExpectedOutput, s.DiagramMermaid,
                InteractivePayloadSanitizer.StripSecrets(s.InteractivePayloadJson))).ToList(),
            l.Resources.Select(r => new LearningResourceDto(
                r.Id, r.CourseId, r.TopicId, r.LessonId, r.Title, r.Provider, r.Url, r.ResourceType, r.RecommendationReason, r.IsRequired)).ToList()
        )).ToList();

        var exerciseDtos = topic.CodingExercises.OrderBy(e => e.IsIndependentChallenge).ThenBy(e => e.Title).Select(e =>
        {
            var latest = e.Submissions.OrderByDescending(s => s.SubmittedAtUtc).FirstOrDefault();
            return new CodingExerciseSummaryDto(
                e.Id, topic.Id, topic.Title, topic.Module.CourseId, topic.Module.Course.Title,
                e.Title, e.Category, e.Difficulty, e.InstructionsMarkdown, e.StarterCode, e.CodeLanguage,
                JsonHelpers.DeserializeStringList(e.AcceptanceCriteriaJson), e.IsIndependentChallenge,
                e.Submissions.Count, latest?.Outcome,
                e.Submissions.Any(s => s.Outcome == ExerciseOutcome.Passed && s.CompletedIndependently));
        }).ToList();

        var assessmentDtos = topic.Assessments.Select(a =>
        {
            var graded = a.Attempts.Where(at => at.Status == AttemptStatus.Graded).ToList();
            return new AssessmentSummaryDto(
                a.Id, a.CourseId, topic.Module.Course.Title, a.TopicId, topic.Title,
                a.Title, a.Description, a.PassingScorePercent, a.TimeLimitMinutes,
                a.QuestionCountToDraw, a.RandomizeQuestions, a.IsDiagnosticPlacement,
                questionCounts.GetValueOrDefault(a.Id, 0),
                a.Attempts.Count, graded.Count > 0 ? graded.Max(g => g.ScorePercent) : null,
                graded.Any(g => g.Passed));
        }).ToList();

        return Ok(new TopicDetailDto(
            topic.Id, topic.ModuleId, topic.Module.Title, topic.Module.CourseId, topic.Module.Course.Title,
            topic.Title, topic.Description, JsonHelpers.DeserializeStringList(topic.LearningObjectivesJson),
            topic.Difficulty, topic.Tier, topic.EstimatedMinutes, topic.SortOrder, topic.IsRequired,
            MasteryEvaluator.ResolveRules(topic.MasteryRulesJson, topic.Module.Course.DefaultMasteryRulesJson),
            topic.PersonalNotes, topic.RevisionSummaryMarkdown, prereqDtos, lessonDtos,
            topic.Resources.Select(r => new LearningResourceDto(r.Id, r.CourseId, r.TopicId, r.LessonId, r.Title, r.Provider, r.Url, r.ResourceType, r.RecommendationReason, r.IsRequired)).ToList(),
            competencyDto, exerciseDtos, assessmentDtos));
    }

    [HttpPost("topics")]
    public async Task<ActionResult<TopicDetailDto>> CreateTopic([FromBody] CreateTopicRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var module = await db.Modules.Include(m => m.Course)
            .FirstOrDefaultAsync(m => m.Id == req.ModuleId && m.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Module not found.");

        var nextOrder = req.SortOrder > 0
            ? req.SortOrder
            : (await db.Topics.Where(t => t.ModuleId == req.ModuleId).MaxAsync(t => (int?)t.SortOrder, ct) ?? 0) + 1;

        var topic = new Topic
        {
            ModuleId = module.Id,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            LearningObjectivesJson = JsonHelpers.Serialize(req.LearningObjectives ?? []),
            Difficulty = req.Difficulty,
            Tier = req.Tier,
            EstimatedMinutes = req.EstimatedMinutes,
            SortOrder = nextOrder,
            IsRequired = req.IsRequired,
            MasteryRulesJson = req.MasteryRules is not null ? JsonHelpers.Serialize(req.MasteryRules) : string.Empty,
            PersonalNotes = req.PersonalNotes?.Trim() ?? string.Empty,
            RevisionSummaryMarkdown = req.RevisionSummaryMarkdown?.Trim() ?? string.Empty
        };

        db.Topics.Add(topic);
        await db.SaveChangesAsync(ct);

        if (req.PrerequisiteTopicIds is { Count: > 0 })
        {
            var candidateIds = req.PrerequisiteTopicIds.Distinct().Where(pid => pid != topic.Id).ToList();
            if (candidateIds.Count > 0)
            {
                var ownedCount = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
                    .CountAsync(t => candidateIds.Contains(t.Id) && t.Module.Course.UserId == userId, ct);
                if (ownedCount != candidateIds.Count)
                    throw new KeyNotFoundException("One or more prerequisite topics were not found.");

                foreach (var pid in candidateIds)
                    db.TopicPrerequisites.Add(new TopicPrerequisite { TopicId = topic.Id, PrerequisiteTopicId = pid });
                await db.SaveChangesAsync(ct);
            }
        }

        var detail = await GetTopicById(topic.Id, ct);
        return Created($"/api/v1/topics/{topic.Id}", (detail.Result as OkObjectResult)?.Value ?? detail.Value);
    }

    [HttpPut("topics/{id:guid}")]
    public async Task<ActionResult<TopicDetailDto>> UpdateTopic(Guid id, [FromBody] UpdateTopicRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var topic = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .Include(t => t.Prerequisites)
            .FirstOrDefaultAsync(t => t.Id == id && t.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Topic not found.");

        topic.Title = req.Title.Trim();
        topic.Description = req.Description?.Trim() ?? string.Empty;
        topic.LearningObjectivesJson = JsonHelpers.Serialize(req.LearningObjectives ?? []);
        topic.Difficulty = req.Difficulty;
        topic.Tier = req.Tier;
        topic.EstimatedMinutes = req.EstimatedMinutes;
        topic.SortOrder = req.SortOrder;
        topic.IsRequired = req.IsRequired;
        if (req.MasteryRules is not null)
            topic.MasteryRulesJson = JsonHelpers.Serialize(req.MasteryRules);
        topic.PersonalNotes = req.PersonalNotes?.Trim() ?? string.Empty;
        topic.RevisionSummaryMarkdown = req.RevisionSummaryMarkdown?.Trim() ?? string.Empty;

        if (req.PrerequisiteTopicIds is not null)
        {
            var candidateIds = req.PrerequisiteTopicIds.Distinct().Where(pid => pid != topic.Id).ToList();
            if (candidateIds.Count > 0)
            {
                var ownedCount = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
                    .CountAsync(t => candidateIds.Contains(t.Id) && t.Module.Course.UserId == userId, ct);
                if (ownedCount != candidateIds.Count)
                    throw new KeyNotFoundException("One or more prerequisite topics were not found.");
            }

            db.TopicPrerequisites.RemoveRange(topic.Prerequisites);
            foreach (var pid in candidateIds)
                db.TopicPrerequisites.Add(new TopicPrerequisite { TopicId = topic.Id, PrerequisiteTopicId = pid });
        }

        await db.SaveChangesAsync(ct);
        return await GetTopicById(id, ct);
    }

    [HttpPut("modules/{moduleId:guid}/topics/reorder")]
    public async Task<IActionResult> ReorderTopics(Guid moduleId, [FromBody] List<ReorderItem> items, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Modules.Include(m => m.Course).AnyAsync(m => m.Id == moduleId && m.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Module not found.");

        var topics = await db.Topics.Where(t => t.ModuleId == moduleId).ToListAsync(ct);
        foreach (var item in items)
        {
            var t = topics.FirstOrDefault(x => x.Id == item.Id);
            if (t is not null) t.SortOrder = item.SortOrder;
        }
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("topics/{id:guid}")]
    public async Task<IActionResult> DeleteTopic(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var topic = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(t => t.Id == id && t.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Topic not found.");

        var depPrereqs = await db.TopicPrerequisites.Where(p => p.PrerequisiteTopicId == id).ToListAsync(ct);
        db.TopicPrerequisites.RemoveRange(depPrereqs);
        db.Topics.Remove(topic);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- LESSONS & SECTIONS ---
    [HttpPost("lessons")]
    public async Task<ActionResult<LessonDto>> CreateLesson([FromBody] CreateLessonRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var ownsTopic = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .AnyAsync(t => t.Id == req.TopicId && t.Module.Course.UserId == userId, ct);
        if (!ownsTopic) throw new KeyNotFoundException("Topic not found.");

        var nextOrder = req.SortOrder > 0
            ? req.SortOrder
            : (await db.Lessons.Where(l => l.TopicId == req.TopicId).MaxAsync(l => (int?)l.SortOrder, ct) ?? 0) + 1;

        var lesson = new Lesson
        {
            TopicId = req.TopicId,
            Title = req.Title.Trim(),
            LessonType = req.LessonType,
            Summary = req.Summary?.Trim() ?? string.Empty,
            SortOrder = nextOrder,
            EstimatedMinutes = req.EstimatedMinutes,
            ExternalUrl = req.ExternalUrl?.Trim() ?? string.Empty
        };

        db.Lessons.Add(lesson);
        await db.SaveChangesAsync(ct);
        await competencyService.RecalculateAndGetDtoAsync(userId, req.TopicId, false, ct);

        return Created($"/api/v1/lessons/{lesson.Id}", new LessonDto(
            lesson.Id, lesson.TopicId, lesson.Title, lesson.LessonType, lesson.Summary,
            lesson.SortOrder, lesson.EstimatedMinutes, lesson.ExternalUrl, false, null, [], []));
    }

    [HttpPut("lessons/{id:guid}")]
    public async Task<ActionResult<LessonDto>> UpdateLesson(Guid id, [FromBody] UpdateLessonRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var lesson = await db.Lessons.Include(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .Include(l => l.Sections)
            .Include(l => l.Resources)
            .FirstOrDefaultAsync(l => l.Id == id && l.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Lesson not found.");

        lesson.Title = req.Title.Trim();
        lesson.LessonType = req.LessonType;
        lesson.Summary = req.Summary?.Trim() ?? string.Empty;
        lesson.SortOrder = req.SortOrder;
        lesson.EstimatedMinutes = req.EstimatedMinutes;
        lesson.ExternalUrl = req.ExternalUrl?.Trim() ?? string.Empty;

        await db.SaveChangesAsync(ct);
        var comp = await db.LessonCompletions.FirstOrDefaultAsync(lc => lc.UserId == userId && lc.LessonId == id, ct);

        return Ok(new LessonDto(
            lesson.Id, lesson.TopicId, lesson.Title, lesson.LessonType, lesson.Summary,
            lesson.SortOrder, lesson.EstimatedMinutes, lesson.ExternalUrl, comp is not null, comp?.CompletedAtUtc,
            lesson.Sections.OrderBy(s => s.SortOrder).Select(s => new LessonSectionDto(
                s.Id, s.LessonId, s.SortOrder, s.SectionType, s.Title, s.ContentMarkdown,
                s.CodeSnippet, s.CodeLanguage, s.ExpectedOutput, s.DiagramMermaid,
                InteractivePayloadSanitizer.StripSecrets(s.InteractivePayloadJson))).ToList(),
            lesson.Resources.Select(r => new LearningResourceDto(
                r.Id, r.CourseId, r.TopicId, r.LessonId, r.Title, r.Provider, r.Url, r.ResourceType, r.RecommendationReason, r.IsRequired)).ToList()));
    }

    [HttpPost("lessons/{id:guid}/complete")]
    public async Task<ActionResult<TopicCompetencyDto>> ToggleLessonComplete(Guid id, [FromQuery] bool completed = true, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var lesson = await db.Lessons.Include(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(l => l.Id == id && l.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Lesson not found.");

        var existing = await db.LessonCompletions.FirstOrDefaultAsync(lc => lc.UserId == userId && lc.LessonId == id, ct);
        if (completed && existing is null)
        {
            db.LessonCompletions.Add(new LessonCompletion { UserId = userId, LessonId = id, CompletedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
        }
        else if (!completed && existing is not null)
        {
            db.LessonCompletions.Remove(existing);
            await db.SaveChangesAsync(ct);
        }

        // Recalculate topic competency — note: completing lessons NEVER grants Mastered on its own!
        var updatedComp = await competencyService.RecalculateAndGetDtoAsync(userId, lesson.TopicId, false, ct);
        return Ok(updatedComp);
    }

    [HttpDelete("lessons/{id:guid}")]
    public async Task<IActionResult> DeleteLesson(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var lesson = await db.Lessons.Include(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(l => l.Id == id && l.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Lesson not found.");

        var topicId = lesson.TopicId;
        db.Lessons.Remove(lesson);
        await db.SaveChangesAsync(ct);
        await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct);
        return NoContent();
    }

    [HttpPost("lesson-sections")]
    public async Task<ActionResult<LessonSectionDto>> CreateLessonSection([FromBody] UpsertLessonSectionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var ownsLesson = await db.Lessons.Include(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .AnyAsync(l => l.Id == req.LessonId && l.Topic.Module.Course.UserId == userId, ct);
        if (!ownsLesson) throw new KeyNotFoundException("Lesson not found.");

        var nextOrder = req.SortOrder > 0
            ? req.SortOrder
            : (await db.LessonSections.Where(s => s.LessonId == req.LessonId).MaxAsync(s => (int?)s.SortOrder, ct) ?? 0) + 1;

        var sec = new LessonSection
        {
            LessonId = req.LessonId,
            SortOrder = nextOrder,
            SectionType = req.SectionType,
            Title = req.Title.Trim(),
            ContentMarkdown = req.ContentMarkdown ?? string.Empty,
            CodeSnippet = req.CodeSnippet ?? string.Empty,
            CodeLanguage = string.IsNullOrWhiteSpace(req.CodeLanguage) ? "csharp" : req.CodeLanguage.Trim(),
            ExpectedOutput = req.ExpectedOutput ?? string.Empty,
            DiagramMermaid = req.DiagramMermaid ?? string.Empty,
            InteractivePayloadJson = req.InteractivePayloadJson ?? string.Empty
        };

        db.LessonSections.Add(sec);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/lesson-sections/{sec.Id}", new LessonSectionDto(
            sec.Id, sec.LessonId, sec.SortOrder, sec.SectionType, sec.Title, sec.ContentMarkdown,
            sec.CodeSnippet, sec.CodeLanguage, sec.ExpectedOutput, sec.DiagramMermaid,
            InteractivePayloadSanitizer.StripSecrets(sec.InteractivePayloadJson)));
    }

    [HttpPost("lesson-sections/{id:guid}/check")]
    public async Task<ActionResult<KnowledgeCheckResultDto>> CheckKnowledgeSection(
        Guid id,
        [FromBody] CheckKnowledgeRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var sec = await db.LessonSections
            .AsNoTracking()
            .Include(s => s.Lesson).ThenInclude(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(s => s.Id == id && s.Lesson.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Lesson section not found.");

        if (sec.SectionType != LessonSectionType.KnowledgeCheck)
            throw new DomainException("This lesson section is not a knowledge check.");

        try
        {
            var eval = InteractivePayloadSanitizer.EvaluateKnowledgeCheck(sec.InteractivePayloadJson, req.SelectedIndex);
            return Ok(new KnowledgeCheckResultDto(sec.Id, eval.IsCorrect, req.SelectedIndex, eval.CorrectIndex, eval.Feedback));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new DomainException(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            throw new DomainException(ex.Message);
        }
    }

    [HttpPut("lesson-sections/{id:guid}")]
    public async Task<ActionResult<LessonSectionDto>> UpdateLessonSection(Guid id, [FromBody] UpsertLessonSectionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var sec = await db.LessonSections
            .Include(s => s.Lesson).ThenInclude(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(s => s.Id == id && s.Lesson.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Lesson section not found.");

        sec.SortOrder = req.SortOrder;
        sec.SectionType = req.SectionType;
        sec.Title = req.Title.Trim();
        sec.ContentMarkdown = req.ContentMarkdown ?? string.Empty;
        sec.CodeSnippet = req.CodeSnippet ?? string.Empty;
        sec.CodeLanguage = string.IsNullOrWhiteSpace(req.CodeLanguage) ? "csharp" : req.CodeLanguage.Trim();
        sec.ExpectedOutput = req.ExpectedOutput ?? string.Empty;
        sec.DiagramMermaid = req.DiagramMermaid ?? string.Empty;
        sec.InteractivePayloadJson = req.InteractivePayloadJson ?? string.Empty;

        await db.SaveChangesAsync(ct);
        return Ok(new LessonSectionDto(
            sec.Id, sec.LessonId, sec.SortOrder, sec.SectionType, sec.Title, sec.ContentMarkdown,
            sec.CodeSnippet, sec.CodeLanguage, sec.ExpectedOutput, sec.DiagramMermaid,
            InteractivePayloadSanitizer.StripSecrets(sec.InteractivePayloadJson)));
    }

    [HttpDelete("lesson-sections/{id:guid}")]
    public async Task<IActionResult> DeleteLessonSection(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var sec = await db.LessonSections
            .Include(s => s.Lesson).ThenInclude(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(s => s.Id == id && s.Lesson.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Lesson section not found.");

        db.LessonSections.Remove(sec);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- LEARNING RESOURCES ---
    [HttpPost("resources")]
    public async Task<ActionResult<LearningResourceDto>> CreateResource([FromBody] CreateLearningResourceRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!req.CourseId.HasValue && !req.TopicId.HasValue && !req.LessonId.HasValue)
            throw new DomainException("A resource must be linked to a course, topic, or lesson.");

        if (req.CourseId.HasValue && !await db.Courses.AnyAsync(c => c.Id == req.CourseId && c.UserId == userId, ct))
            throw new KeyNotFoundException("Course not found.");
        if (req.TopicId.HasValue && !await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course).AnyAsync(t => t.Id == req.TopicId && t.Module.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Topic not found.");
        if (req.LessonId.HasValue && !await db.Lessons.Include(l => l.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course).AnyAsync(l => l.Id == req.LessonId && l.Topic.Module.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Lesson not found.");

        var res = new LearningResource
        {
            CourseId = req.CourseId,
            TopicId = req.TopicId,
            LessonId = req.LessonId,
            Title = req.Title.Trim(),
            Provider = req.Provider?.Trim() ?? string.Empty,
            Url = req.Url.Trim(),
            ResourceType = string.IsNullOrWhiteSpace(req.ResourceType) ? "Documentation" : req.ResourceType.Trim(),
            RecommendationReason = req.RecommendationReason?.Trim() ?? string.Empty,
            IsRequired = req.IsRequired
        };

        db.LearningResources.Add(res);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/resources/{res.Id}", new LearningResourceDto(
            res.Id, res.CourseId, res.TopicId, res.LessonId, res.Title, res.Provider,
            res.Url, res.ResourceType, res.RecommendationReason, res.IsRequired));
    }

    [HttpDelete("resources/{id:guid}")]
    public async Task<IActionResult> DeleteResource(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var res = await db.LearningResources
            .Include(r => r.Course)
            .Include(r => r.Topic).ThenInclude(t => t!.Module).ThenInclude(m => m.Course)
            .Include(r => r.Lesson).ThenInclude(l => l!.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new KeyNotFoundException("Resource not found.");

        var ownerId = res.Course?.UserId ?? res.Topic?.Module.Course.UserId ?? res.Lesson?.Topic.Module.Course.UserId;
        if (ownerId != userId) throw new KeyNotFoundException("Resource not found.");

        db.LearningResources.Remove(res);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
