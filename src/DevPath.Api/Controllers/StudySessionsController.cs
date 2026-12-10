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
[Route("api/v1/study-sessions")]
public class StudySessionsController(DevPathDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<StudySessionDto>>> GetRecent(
        [FromQuery] Guid? courseId = null,
        [FromQuery] StudySessionCategory? category = null,
        [FromQuery] int take = 50,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.StudySessions
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.Topic)
            .Where(s => s.UserId == userId);

        if (courseId.HasValue) query = query.Where(s => s.CourseId == courseId.Value);
        if (category.HasValue) query = query.Where(s => s.Category == category.Value);

        var items = await query
            .OrderByDescending(s => s.StartedAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .Select(s => new StudySessionDto(
                s.Id, s.CourseId, s.Course != null ? s.Course.Title : null,
                s.TopicId, s.Topic != null ? s.Topic.Title : null,
                s.Category, s.StartedAtUtc, s.EndedAtUtc, s.DurationMinutes, s.FocusTargetMinutes,
                s.WasInterrupted, s.InterruptionNotes, s.SessionNotes, s.EndedAtUtc == null))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("active")]
    public async Task<ActionResult<StudySessionDto?>> GetActive(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var active = await db.StudySessions
            .AsNoTracking()
            .Include(s => s.Course)
            .Include(s => s.Topic)
            .Where(s => s.UserId == userId && s.EndedAtUtc == null)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (active is null) return Ok(null);

        return Ok(new StudySessionDto(
            active.Id, active.CourseId, active.Course?.Title, active.TopicId, active.Topic?.Title,
            active.Category, active.StartedAtUtc, active.EndedAtUtc, active.DurationMinutes,
            active.FocusTargetMinutes, active.WasInterrupted, active.InterruptionNotes, active.SessionNotes, true));
    }

    [HttpPost("start")]
    public async Task<ActionResult<StudySessionDto>> Start([FromBody] StartStudySessionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var hasActive = await db.StudySessions.AnyAsync(s => s.UserId == userId && s.EndedAtUtc == null, ct);
        if (hasActive)
            throw new DomainException("You already have an active study session running. Stop it before starting a new one.", StatusCodes.Status409Conflict);

        await EnsureOwnsCourseAndTopicAsync(userId, req.CourseId, req.TopicId, ct);

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var session = new StudySession
        {
            UserId = userId,
            CourseId = req.CourseId,
            TopicId = req.TopicId,
            Category = req.Category,
            StartedAtUtc = DateTime.UtcNow,
            FocusTargetMinutes = req.FocusTargetMinutes ?? user.FocusDurationMinutes,
            SessionNotes = req.SessionNotes?.Trim() ?? string.Empty
        };

        db.StudySessions.Add(session);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/study-sessions/{session.Id}", new StudySessionDto(
            session.Id, session.CourseId, null, session.TopicId, null, session.Category,
            session.StartedAtUtc, null, 0, session.FocusTargetMinutes, false, "", session.SessionNotes, true));
    }

    [HttpPost("{id:guid}/stop")]
    public async Task<ActionResult<StudySessionDto>> Stop(Guid id, [FromBody] StopStudySessionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var session = await db.StudySessions
            .Include(s => s.Course)
            .Include(s => s.Topic)
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Study session not found.");

        if (session.EndedAtUtc.HasValue)
            throw new DomainException("This study session has already ended.");

        session.EndedAtUtc = DateTime.UtcNow;
        var elapsed = Math.Max(1, (int)Math.Round((session.EndedAtUtc.Value - session.StartedAtUtc).TotalMinutes));
        session.DurationMinutes = req.OverrideDurationMinutes.HasValue
            ? Math.Clamp(req.OverrideDurationMinutes.Value, 1, 600)
            : elapsed;
        session.WasInterrupted = req.WasInterrupted;
        session.InterruptionNotes = req.InterruptionNotes?.Trim() ?? string.Empty;
        if (req.SessionNotes is not null)
            session.SessionNotes = req.SessionNotes.Trim();

        await db.SaveChangesAsync(ct);

        return Ok(new StudySessionDto(
            session.Id, session.CourseId, session.Course?.Title, session.TopicId, session.Topic?.Title,
            session.Category, session.StartedAtUtc, session.EndedAtUtc, session.DurationMinutes,
            session.FocusTargetMinutes, session.WasInterrupted, session.InterruptionNotes, session.SessionNotes, false));
    }

    [HttpPost]
    public async Task<ActionResult<StudySessionDto>> LogManual([FromBody] LogStudySessionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        await EnsureOwnsCourseAndTopicAsync(userId, req.CourseId, req.TopicId, ct);
        var start = req.StartedAtUtc ?? DateTime.UtcNow.AddMinutes(-req.DurationMinutes);
        var session = new StudySession
        {
            UserId = userId,
            CourseId = req.CourseId,
            TopicId = req.TopicId,
            Category = req.Category,
            StartedAtUtc = start,
            EndedAtUtc = start.AddMinutes(req.DurationMinutes),
            DurationMinutes = req.DurationMinutes,
            FocusTargetMinutes = req.DurationMinutes,
            WasInterrupted = req.WasInterrupted,
            InterruptionNotes = req.InterruptionNotes?.Trim() ?? string.Empty,
            SessionNotes = req.SessionNotes?.Trim() ?? string.Empty
        };

        db.StudySessions.Add(session);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/study-sessions/{session.Id}", new StudySessionDto(
            session.Id, session.CourseId, null, session.TopicId, null, session.Category,
            session.StartedAtUtc, session.EndedAtUtc, session.DurationMinutes, session.FocusTargetMinutes,
            session.WasInterrupted, session.InterruptionNotes, session.SessionNotes, false));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var session = await db.StudySessions.FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Study session not found.");
        db.StudySessions.Remove(session);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("summary")]
    public async Task<ActionResult<StudyTimeSummaryDto>> GetSummary(CancellationToken ct)
    {
        var userId = User.GetUserId();
        return Ok(await ComputeSummaryAsync(db, userId, ct));
    }

    private async Task EnsureOwnsCourseAndTopicAsync(Guid userId, Guid? courseId, Guid? topicId, CancellationToken ct)
    {
        if (courseId.HasValue && !await db.Courses.AnyAsync(c => c.Id == courseId.Value && c.UserId == userId, ct))
            throw new KeyNotFoundException("Course not found.");
        if (topicId.HasValue && !await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
                .AnyAsync(t => t.Id == topicId.Value && t.Module.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Topic not found.");
    }

    internal static async Task<StudyTimeSummaryDto> ComputeSummaryAsync(DevPathDbContext db, Guid userId, CancellationToken ct)
    {
        var completed = await db.StudySessions
            .AsNoTracking()
            .Include(s => s.Course)
            .Where(s => s.UserId == userId && s.EndedAtUtc != null)
            .ToListAsync(ct);

        var today = DateTime.UtcNow.Date;
        var weekStart = today.AddDays(-6);
        var monthStart = today.AddDays(-29);

        var todayMin = completed.Where(s => s.StartedAtUtc.Date == today).Sum(s => s.DurationMinutes);
        var weekMin = completed.Where(s => s.StartedAtUtc.Date >= weekStart).Sum(s => s.DurationMinutes);
        var monthMin = completed.Where(s => s.StartedAtUtc.Date >= monthStart).Sum(s => s.DurationMinutes);
        var allMin = completed.Sum(s => s.DurationMinutes);

        var productive = completed.Count(s => !s.WasInterrupted);
        var interrupted = completed.Count(s => s.WasInterrupted);

        var streak = ComputeStreakDays(completed.Select(s => s.StartedAtUtc.Date).Distinct().ToHashSet(), today);

        var byCourse = completed
            .GroupBy(s => s.Course?.Title ?? "General / Unassigned")
            .Select(g => new NamedMetricDto(g.Key, g.Sum(x => x.DurationMinutes), g.Count()))
            .OrderByDescending(m => m.Value)
            .ToList();

        var byCategory = completed
            .GroupBy(s => s.Category.ToString())
            .Select(g => new NamedMetricDto(g.Key, g.Sum(x => x.DurationMinutes), g.Count()))
            .OrderByDescending(m => m.Value)
            .ToList();

        var last14 = Enumerable.Range(0, 14)
            .Select(offset => today.AddDays(-13 + offset))
            .Select(d =>
            {
                var daySessions = completed.Where(s => s.StartedAtUtc.Date == d).ToList();
                return new DailyStudyMetricDto(d.ToString("yyyy-MM-dd"), daySessions.Sum(x => x.DurationMinutes), daySessions.Count);
            }).ToList();

        return new StudyTimeSummaryDto(
            todayMin, weekMin, monthMin, allMin, completed.Count, productive, interrupted, streak,
            byCourse, byCategory, last14);
    }

    internal static int ComputeStreakDays(HashSet<DateTime> activeDates, DateTime todayUtcDate)
    {
        if (activeDates.Count == 0) return 0;
        var cursor = activeDates.Contains(todayUtcDate) ? todayUtcDate : todayUtcDate.AddDays(-1);
        int streak = 0;
        while (activeDates.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }
}
