using DevPath.Api.Extensions;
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
[Route("api/v1/debugging-journal")]
public class DebuggingJournalController(DevPathDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DebuggingRecordDto>>> GetAll(
        [FromQuery] string? language = null,
        [FromQuery] string? framework = null,
        [FromQuery] string? errorCategory = null,
        [FromQuery] DifficultyLevel? difficulty = null,
        [FromQuery] bool? resolved = null,
        [FromQuery] string? q = null,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.DebuggingRecords
            .AsNoTracking()
            .Include(d => d.Topic)
            .Where(d => d.UserId == userId);

        if (!string.IsNullOrWhiteSpace(language))
            query = query.Where(d => d.Language.ToLower() == language.Trim().ToLower());
        if (!string.IsNullOrWhiteSpace(framework))
            query = query.Where(d => d.Framework.ToLower() == framework.Trim().ToLower());
        if (!string.IsNullOrWhiteSpace(errorCategory))
            query = query.Where(d => d.ErrorCategory.ToLower() == errorCategory.Trim().ToLower());
        if (difficulty.HasValue)
            query = query.Where(d => d.Difficulty == difficulty.Value);
        if (resolved.HasValue)
            query = query.Where(d => d.Resolved == resolved.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(d =>
                d.Title.ToLower().Contains(term) ||
                d.ErrorMessage.ToLower().Contains(term) ||
                d.RootCause.ToLower().Contains(term) ||
                d.LessonsLearned.ToLower().Contains(term));
        }

        var items = await query
            .OrderByDescending(d => d.UpdatedAtUtc)
            .Select(d => MapDto(d))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DebuggingRecordDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var record = await db.DebuggingRecords
            .AsNoTracking()
            .Include(d => d.Topic)
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Debugging record not found.");
        return Ok(MapDto(record));
    }

    [HttpPost]
    public async Task<ActionResult<DebuggingRecordDto>> Create([FromBody] UpsertDebuggingRecordRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (req.TopicId.HasValue && !await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
                .AnyAsync(t => t.Id == req.TopicId.Value && t.Module.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Topic not found.");
        var rec = new DebuggingRecord
        {
            UserId = userId,
            TopicId = req.TopicId,
            Title = req.Title.Trim(),
            Language = req.Language.Trim(),
            Framework = req.Framework?.Trim() ?? string.Empty,
            ErrorCategory = req.ErrorCategory.Trim(),
            Difficulty = req.Difficulty,
            ProblemDescription = req.ProblemDescription.Trim(),
            ErrorMessage = req.ErrorMessage?.Trim() ?? string.Empty,
            CodeLocation = req.CodeLocation?.Trim() ?? string.Empty,
            InitialHypothesis = req.InitialHypothesis?.Trim() ?? string.Empty,
            InvestigationSteps = req.InvestigationSteps?.Trim() ?? string.Empty,
            RootCause = req.RootCause?.Trim() ?? string.Empty,
            Solution = req.Solution?.Trim() ?? string.Empty,
            LessonsLearned = req.LessonsLearned?.Trim() ?? string.Empty,
            UsedExternalAssistance = req.UsedExternalAssistance,
            Resolved = req.Resolved
        };

        db.DebuggingRecords.Add(rec);
        await db.SaveChangesAsync(ct);

        var loaded = await db.DebuggingRecords.AsNoTracking().Include(d => d.Topic).FirstAsync(d => d.Id == rec.Id, ct);
        return Created($"/api/v1/debugging-journal/{rec.Id}", MapDto(loaded));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DebuggingRecordDto>> Update(Guid id, [FromBody] UpsertDebuggingRecordRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var rec = await db.DebuggingRecords.Include(d => d.Topic)
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Debugging record not found.");

        if (req.TopicId.HasValue && !await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
                .AnyAsync(t => t.Id == req.TopicId.Value && t.Module.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Topic not found.");

        rec.TopicId = req.TopicId;
        rec.Title = req.Title.Trim();
        rec.Language = req.Language.Trim();
        rec.Framework = req.Framework?.Trim() ?? string.Empty;
        rec.ErrorCategory = req.ErrorCategory.Trim();
        rec.Difficulty = req.Difficulty;
        rec.ProblemDescription = req.ProblemDescription.Trim();
        rec.ErrorMessage = req.ErrorMessage?.Trim() ?? string.Empty;
        rec.CodeLocation = req.CodeLocation?.Trim() ?? string.Empty;
        rec.InitialHypothesis = req.InitialHypothesis?.Trim() ?? string.Empty;
        rec.InvestigationSteps = req.InvestigationSteps?.Trim() ?? string.Empty;
        rec.RootCause = req.RootCause?.Trim() ?? string.Empty;
        rec.Solution = req.Solution?.Trim() ?? string.Empty;
        rec.LessonsLearned = req.LessonsLearned?.Trim() ?? string.Empty;
        rec.UsedExternalAssistance = req.UsedExternalAssistance;
        rec.Resolved = req.Resolved;

        await db.SaveChangesAsync(ct);
        return Ok(MapDto(rec));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var rec = await db.DebuggingRecords.FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Debugging record not found.");
        db.DebuggingRecords.Remove(rec);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static DebuggingRecordDto MapDto(DebuggingRecord d) => new(
        d.Id, d.TopicId, d.Topic?.Title, d.Title, d.Language, d.Framework, d.ErrorCategory, d.Difficulty,
        d.ProblemDescription, d.ErrorMessage, d.CodeLocation, d.InitialHypothesis, d.InvestigationSteps,
        d.RootCause, d.Solution, d.LessonsLearned, d.UsedExternalAssistance, d.Resolved,
        d.CreatedAtUtc, d.UpdatedAtUtc);
}
