using DevPath.Api.Extensions;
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
[Route("api/v1/coding-lab")]
public class CodingLabController(DevPathDbContext db, CompetencyService competencyService) : ControllerBase
{
    [HttpGet("exercises")]
    public async Task<ActionResult<List<CodingExerciseSummaryDto>>> GetExercises(
        [FromQuery] Guid? courseId = null,
        [FromQuery] Guid? topicId = null,
        [FromQuery] CodingExerciseCategory? category = null,
        [FromQuery] bool? independentOnly = null,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.CodingExercises
            .AsNoTracking()
            .Include(e => e.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .Include(e => e.Submissions.Where(s => s.UserId == userId))
            .Where(e => e.Topic.Module.Course.UserId == userId);

        if (courseId.HasValue) query = query.Where(e => e.Topic.Module.CourseId == courseId.Value);
        if (topicId.HasValue) query = query.Where(e => e.TopicId == topicId.Value);
        if (category.HasValue) query = query.Where(e => e.Category == category.Value);
        if (independentOnly == true) query = query.Where(e => e.IsIndependentChallenge);

        var items = await query.OrderBy(e => e.Topic.Module.Course.Title).ThenBy(e => e.Title).ToListAsync(ct);

        var dtos = items.Select(e =>
        {
            var latest = e.Submissions.OrderByDescending(s => s.SubmittedAtUtc).FirstOrDefault();
            return new CodingExerciseSummaryDto(
                e.Id, e.TopicId, e.Topic.Title, e.Topic.Module.CourseId, e.Topic.Module.Course.Title,
                e.Title, e.Category, e.Difficulty, e.InstructionsMarkdown, e.StarterCode, e.CodeLanguage,
                JsonHelpers.DeserializeStringList(e.AcceptanceCriteriaJson), e.IsIndependentChallenge,
                e.Submissions.Count, latest?.Outcome,
                e.Submissions.Any(s => s.Outcome == ExerciseOutcome.Passed && s.CompletedIndependently));
        }).ToList();

        return Ok(dtos);
    }

    [HttpPost("exercises")]
    public async Task<ActionResult<CodingExerciseSummaryDto>> CreateExercise([FromBody] CreateCodingExerciseRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var topic = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(t => t.Id == req.TopicId && t.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Topic not found.");

        var ex = new CodingExercise
        {
            TopicId = topic.Id,
            Title = req.Title.Trim(),
            Category = req.Category,
            Difficulty = req.Difficulty,
            InstructionsMarkdown = req.InstructionsMarkdown.Trim(),
            StarterCode = req.StarterCode ?? string.Empty,
            CodeLanguage = string.IsNullOrWhiteSpace(req.CodeLanguage) ? "csharp" : req.CodeLanguage.Trim(),
            AcceptanceCriteriaJson = JsonHelpers.Serialize(req.AcceptanceCriteria ?? []),
            IsIndependentChallenge = req.IsIndependentChallenge
        };

        db.CodingExercises.Add(ex);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/coding-lab/exercises/{ex.Id}", new CodingExerciseSummaryDto(
            ex.Id, topic.Id, topic.Title, topic.Module.CourseId, topic.Module.Course.Title,
            ex.Title, ex.Category, ex.Difficulty, ex.InstructionsMarkdown, ex.StarterCode, ex.CodeLanguage,
            JsonHelpers.DeserializeStringList(ex.AcceptanceCriteriaJson), ex.IsIndependentChallenge,
            0, null, false));
    }

    [HttpDelete("exercises/{id:guid}")]
    public async Task<IActionResult> DeleteExercise(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var ex = await db.CodingExercises.Include(e => e.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(e => e.Id == id && e.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Coding exercise not found.");

        var topicId = ex.TopicId;
        db.CodingExercises.Remove(ex);
        await db.SaveChangesAsync(ct);
        await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct);
        return NoContent();
    }

    [HttpGet("submissions")]
    public async Task<ActionResult<List<ExerciseSubmissionDto>>> GetSubmissions([FromQuery] Guid? exerciseId = null, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.ExerciseSubmissions
            .AsNoTracking()
            .Include(s => s.CodingExercise).ThenInclude(e => e.Topic)
            .Where(s => s.UserId == userId);

        if (exerciseId.HasValue) query = query.Where(s => s.CodingExerciseId == exerciseId.Value);

        var items = await query
            .OrderByDescending(s => s.SubmittedAtUtc)
            .Take(100)
            .Select(s => new ExerciseSubmissionDto(
                s.Id, s.CodingExerciseId, s.CodingExercise.Title, s.CodingExercise.TopicId,
                s.CodingExercise.Topic.Title, s.ApproachNotes, s.RepoOrCommitUrl, s.SubmittedCode,
                s.Outcome, s.DifficultiesNotes, s.CompletedIndependently, s.SubmittedAtUtc))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost("submissions")]
    public async Task<ActionResult<ExerciseSubmissionDto>> CreateSubmission([FromBody] CreateExerciseSubmissionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var ex = await db.CodingExercises.Include(e => e.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(e => e.Id == req.CodingExerciseId && e.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Coding exercise not found.");

        var sub = new ExerciseSubmission
        {
            UserId = userId,
            CodingExerciseId = ex.Id,
            ApproachNotes = req.ApproachNotes?.Trim() ?? string.Empty,
            RepoOrCommitUrl = req.RepoOrCommitUrl?.Trim() ?? string.Empty,
            SubmittedCode = req.SubmittedCode ?? string.Empty,
            Outcome = req.Outcome,
            DifficultiesNotes = req.DifficultiesNotes?.Trim() ?? string.Empty,
            CompletedIndependently = req.CompletedIndependently,
            SubmittedAtUtc = DateTime.UtcNow
        };

        db.ExerciseSubmissions.Add(sub);
        await db.SaveChangesAsync(ct);

        // Immediately recalculate mastery evidence!
        await competencyService.RecalculateAndGetDtoAsync(userId, ex.TopicId, false, ct);

        return Created($"/api/v1/coding-lab/submissions/{sub.Id}", new ExerciseSubmissionDto(
            sub.Id, ex.Id, ex.Title, ex.TopicId, ex.Topic.Title, sub.ApproachNotes, sub.RepoOrCommitUrl,
            sub.SubmittedCode, sub.Outcome, sub.DifficultiesNotes, sub.CompletedIndependently, sub.SubmittedAtUtc));
    }
}
