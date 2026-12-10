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
[Route("api/v1/revisions")]
public class RevisionsController(DevPathDbContext db, CompetencyService competencyService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<RevisionItemDto>>> GetSchedules([FromQuery] bool dueOnly = false, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var now = DateTime.UtcNow;

        var schedules = await db.RevisionSchedules
            .AsNoTracking()
            .Include(r => r.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .Include(r => r.Topic).ThenInclude(t => t.Questions).ThenInclude(q => q.Options)
            .Where(r => r.UserId == userId)
            .OrderBy(r => r.NextDueAtUtc)
            .ToListAsync(ct);

        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        var items = schedules.Select(r =>
        {
            var isDue = r.Status != RevisionStatus.Paused && r.NextDueAtUtc <= now;
            var isOverdue = r.Status != RevisionStatus.Paused && r.NextDueAtUtc <= now.AddHours(-24);
            var effectiveStatus = r.Status == RevisionStatus.Paused
                ? RevisionStatus.Paused
                : isOverdue ? RevisionStatus.Overdue : isDue ? RevisionStatus.Due : RevisionStatus.Active;

            var stage = comps.TryGetValue(r.TopicId, out var tc) ? tc.EffectiveStage : CompetencyStage.NotStarted;

            var quickQuestions = r.Topic.Questions
                .Take(3)
                .Select(q => new QuestionDto(
                    q.Id, q.AssessmentId, q.TopicId, r.Topic.Title, q.QuestionType,
                    q.PromptMarkdown, q.CodeSnippet, q.CodeLanguage, q.Difficulty, q.Points, q.RequiresManualGrading,
                    q.Options.OrderBy(o => o.SortOrder).Select(o => new QuestionOptionDto(o.Id, o.Label, o.SortOrder, o.IsCorrect)).ToList(),
                    q.ReferenceAnswer, q.ExplanationMarkdown))
                .ToList();

            return new RevisionItemDto(
                r.Id, r.TopicId, r.Topic.Title, r.Topic.Module.CourseId, r.Topic.Module.Course.Title,
                stage, r.CurrentStepIndex, RevisionScheduler.GetIntervals(r.IntervalsDaysJson),
                r.NextDueAtUtc, effectiveStatus, isDue, isOverdue, r.ConsecutivePasses,
                r.LastReviewedAtUtc, r.Topic.RevisionSummaryMarkdown, quickQuestions);
        }).ToList();

        if (dueOnly)
            items = items.Where(i => i.IsDueNow).ToList();

        return Ok(items);
    }

    [HttpPost("topic/{topicId:guid}/schedule")]
    public async Task<ActionResult<RevisionItemDto>> ScheduleTopic(Guid topicId, [FromQuery] bool dueNow = false, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var owns = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .AnyAsync(t => t.Id == topicId && t.Module.Course.UserId == userId, ct);
        if (!owns) throw new KeyNotFoundException("Topic not found.");

        await competencyService.EnsureRevisionScheduleAsync(userId, topicId, dueNow, ct);
        var all = await GetSchedules(false, ct);
        var list = (all.Result as OkObjectResult)?.Value as List<RevisionItemDto> ?? all.Value!;
        var item = list.First(i => i.TopicId == topicId);
        return Ok(item);
    }

    [HttpPost("{scheduleId:guid}/review")]
    public async Task<ActionResult<RevisionLogDto>> SubmitReview(
        Guid scheduleId,
        [FromBody] SubmitRevisionRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var schedule = await db.RevisionSchedules
            .Include(r => r.Topic)
            .FirstOrDefaultAsync(r => r.Id == scheduleId && r.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Revision schedule not found.");

        var now = DateTime.UtcNow;
        var next = RevisionScheduler.ComputeNextReview(schedule, req.Outcome, req.RecallRating, now);

        schedule.CurrentStepIndex = next.NewStepIndex;
        schedule.NextDueAtUtc = next.NextDueAtUtc;
        schedule.ConsecutivePasses = next.NewConsecutivePasses;
        schedule.LastReviewedAtUtc = now;
        schedule.Status = RevisionStatus.Active;

        var log = new RevisionLog
        {
            RevisionScheduleId = schedule.Id,
            UserId = userId,
            TopicId = schedule.TopicId,
            ReviewedAtUtc = now,
            RecallRating = req.RecallRating,
            Outcome = req.Outcome,
            Notes = req.Notes?.Trim() ?? string.Empty,
            IntervalBeforeDays = next.IntervalBeforeDays,
            IntervalAfterDays = next.IntervalAfterDays
        };
        db.RevisionLogs.Add(log);

        var comp = await competencyService.GetOrCreateAsync(userId, schedule.TopicId, ct);
        comp.LastRevisionAtUtc = now;
        await db.SaveChangesAsync(ct);

        // Failed revision returns topic to NeedsRevision; passed revision clears NeedsRevision if requirements are met
        if (next.ShouldMarkNeedsRevision)
        {
            await competencyService.RecalculateAndGetDtoAsync(userId, schedule.TopicId, forceNeedsRevision: true, ct);
        }
        else if (req.Outcome == RevisionOutcome.Passed && comp.Stage == CompetencyStage.NeedsRevision)
        {
            comp.Stage = CompetencyStage.Practising;
            await db.SaveChangesAsync(ct);
            await competencyService.RecalculateAndGetDtoAsync(userId, schedule.TopicId, forceNeedsRevision: false, ct);
        }

        return Created($"/api/v1/revisions/history/{log.Id}", new RevisionLogDto(
            log.Id, log.TopicId, schedule.Topic.Title, log.ReviewedAtUtc, log.RecallRating,
            log.Outcome, log.Notes, log.IntervalBeforeDays, log.IntervalAfterDays));
    }

    [HttpPut("{scheduleId:guid}/intervals")]
    public async Task<IActionResult> UpdateIntervals(
        Guid scheduleId,
        [FromBody] UpdateRevisionIntervalsRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var schedule = await db.RevisionSchedules.FirstOrDefaultAsync(r => r.Id == scheduleId && r.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Revision schedule not found.");

        var cleaned = req.IntervalsDays.Where(d => d >= 1 && d <= 365).Distinct().OrderBy(d => d).ToList();
        if (cleaned.Count == 0)
            throw new DomainException("Provide at least one valid positive interval in days.");

        schedule.IntervalsDaysJson = JsonHelpers.Serialize(cleaned);
        schedule.CurrentStepIndex = Math.Clamp(schedule.CurrentStepIndex, 0, cleaned.Count - 1);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("history")]
    public async Task<ActionResult<List<RevisionLogDto>>> GetHistory([FromQuery] Guid? topicId = null, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.RevisionLogs
            .AsNoTracking()
            .Include(l => l.Topic)
            .Where(l => l.UserId == userId);

        if (topicId.HasValue) query = query.Where(l => l.TopicId == topicId.Value);

        var logs = await query
            .OrderByDescending(l => l.ReviewedAtUtc)
            .Take(100)
            .Select(l => new RevisionLogDto(
                l.Id, l.TopicId, l.Topic.Title, l.ReviewedAtUtc, l.RecallRating,
                l.Outcome, l.Notes, l.IntervalBeforeDays, l.IntervalAfterDays))
            .ToListAsync(ct);

        return Ok(logs);
    }
}
