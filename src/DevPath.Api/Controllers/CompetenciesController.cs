using DevPath.Api.Extensions;
using DevPath.Core.Domain;
using DevPath.Core.DTOs;
using DevPath.Infrastructure.Data;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/competencies")]
public class CompetenciesController(DevPathDbContext db, CompetencyService competencyService) : ControllerBase
{
    [HttpGet("topic/{topicId:guid}")]
    public async Task<ActionResult<TopicCompetencyDto>> GetTopicCompetency(Guid topicId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        await EnsureOwnsTopicAsync(userId, topicId, ct);
        return Ok(await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct));
    }

    [HttpPut("topic/{topicId:guid}/teach-back")]
    public async Task<ActionResult<TopicCompetencyDto>> SubmitTeachBack(
        Guid topicId,
        [FromBody] SubmitTeachBackRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        await EnsureOwnsTopicAsync(userId, topicId, ct);

        var comp = await competencyService.GetOrCreateAsync(userId, topicId, ct);
        comp.TeachBackText = req.TeachBackText.Trim();
        if (req.ConfidenceRating.HasValue)
            comp.ConfidenceRating = req.ConfidenceRating.Value;

        await db.SaveChangesAsync(ct);
        return Ok(await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct));
    }

    [HttpPut("topic/{topicId:guid}/confidence")]
    public async Task<ActionResult<TopicCompetencyDto>> UpdateConfidence(
        Guid topicId,
        [FromBody] UpdateConfidenceRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        await EnsureOwnsTopicAsync(userId, topicId, ct);

        var comp = await competencyService.GetOrCreateAsync(userId, topicId, ct);
        comp.ConfidenceRating = req.ConfidenceRating;
        await db.SaveChangesAsync(ct);

        return Ok(await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct));
    }

    [HttpPost("topic/{topicId:guid}/evaluate")]
    public async Task<ActionResult<TopicCompetencyDto>> EvaluateTopic(Guid topicId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        await EnsureOwnsTopicAsync(userId, topicId, ct);
        return Ok(await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct));
    }

    [HttpPost("topic/{topicId:guid}/override")]
    public async Task<ActionResult<TopicCompetencyDto>> ManualOverride(
        Guid topicId,
        [FromBody] ManualMasteryOverrideRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        await EnsureOwnsTopicAsync(userId, topicId, ct);

        var comp = await competencyService.GetOrCreateAsync(userId, topicId, ct);
        comp.ManualOverrideStage = req.OverrideStage;
        comp.ManualOverrideReason = req.OverrideStage.HasValue ? req.Reason.Trim() : string.Empty;
        comp.ManualOverrideAtUtc = req.OverrideStage.HasValue ? DateTime.UtcNow : null;

        await db.SaveChangesAsync(ct);
        return Ok(await competencyService.RecalculateAndGetDtoAsync(userId, topicId, false, ct));
    }

    private async Task EnsureOwnsTopicAsync(Guid userId, Guid topicId, CancellationToken ct)
    {
        var owns = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .AnyAsync(t => t.Id == topicId && t.Module.Course.UserId == userId, ct);
        if (!owns) throw new KeyNotFoundException("Topic not found.");
    }
}
