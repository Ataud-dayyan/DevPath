using DevPath.Api.Extensions;
using DevPath.Api.Middleware;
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
[Route("api/v1/projects")]
public class ProjectsController(DevPathDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProjectDto>>> GetAll([FromQuery] ProjectStatus? status = null, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.Projects
            .AsNoTracking()
            .Include(p => p.Milestones)
            .Include(p => p.Tasks)
            .Include(p => p.SkillLinks).ThenInclude(s => s.Course)
            .Include(p => p.SkillLinks).ThenInclude(s => s.Module)
            .Include(p => p.SkillLinks).ThenInclude(s => s.Topic)
            .Where(p => p.UserId == userId);

        if (status.HasValue) query = query.Where(p => p.Status == status.Value);

        var projects = await query.OrderByDescending(p => p.UpdatedAtUtc).ToListAsync(ct);
        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, tc => tc.EffectiveStage, ct);

        return Ok(projects.Select(p => MapDto(p, comps)).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProjectDto>> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var project = await db.Projects
            .AsNoTracking()
            .Include(p => p.Milestones)
            .Include(p => p.Tasks)
            .Include(p => p.SkillLinks).ThenInclude(s => s.Course)
            .Include(p => p.SkillLinks).ThenInclude(s => s.Module)
            .Include(p => p.SkillLinks).ThenInclude(s => s.Topic)
            .FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Project not found.");

        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, tc => tc.EffectiveStage, ct);

        return Ok(MapDto(project, comps));
    }

    [HttpPost]
    public async Task<ActionResult<ProjectDto>> Create([FromBody] UpsertProjectRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var p = new Project
        {
            UserId = userId,
            Name = req.Name.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            TechnologiesJson = JsonHelpers.Serialize(req.Technologies ?? []),
            SkillsPractisedJson = JsonHelpers.Serialize(req.SkillsPractised ?? []),
            GitHubRepoUrl = req.GitHubRepoUrl?.Trim() ?? string.Empty,
            DeploymentUrl = req.DeploymentUrl?.Trim() ?? string.Empty,
            Status = req.Status,
            StartDateUtc = req.StartDateUtc ?? (req.Status == ProjectStatus.Active ? DateTime.UtcNow : null),
            CompletionDateUtc = req.CompletionDateUtc ?? (req.Status == ProjectStatus.Completed ? DateTime.UtcNow : null),
            TechnicalChallenges = req.TechnicalChallenges?.Trim() ?? string.Empty,
            LessonsLearned = req.LessonsLearned?.Trim() ?? string.Empty
        };

        db.Projects.Add(p);
        await db.SaveChangesAsync(ct);
        var created = await GetById(p.Id, ct);
        return Created($"/api/v1/projects/{p.Id}", (created.Result as OkObjectResult)?.Value ?? created.Value);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProjectDto>> Update(Guid id, [FromBody] UpsertProjectRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Project not found.");

        p.Name = req.Name.Trim();
        p.Description = req.Description?.Trim() ?? string.Empty;
        p.TechnologiesJson = JsonHelpers.Serialize(req.Technologies ?? []);
        p.SkillsPractisedJson = JsonHelpers.Serialize(req.SkillsPractised ?? []);
        p.GitHubRepoUrl = req.GitHubRepoUrl?.Trim() ?? string.Empty;
        p.DeploymentUrl = req.DeploymentUrl?.Trim() ?? string.Empty;
        p.Status = req.Status;
        p.StartDateUtc = req.StartDateUtc;
        p.CompletionDateUtc = req.CompletionDateUtc;
        p.TechnicalChallenges = req.TechnicalChallenges?.Trim() ?? string.Empty;
        p.LessonsLearned = req.LessonsLearned?.Trim() ?? string.Empty;

        await db.SaveChangesAsync(ct);
        return await GetById(id, ct);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var p = await db.Projects.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Project not found.");
        db.Projects.Remove(p);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- MILESTONES ---
    [HttpPost("{projectId:guid}/milestones")]
    public async Task<ActionResult<ProjectMilestoneDto>> AddMilestone(Guid projectId, [FromBody] UpsertMilestoneRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Projects.AnyAsync(p => p.Id == projectId && p.UserId == userId, ct))
            throw new KeyNotFoundException("Project not found.");

        var m = new ProjectMilestone
        {
            ProjectId = projectId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            DueDateUtc = req.DueDateUtc,
            IsCompleted = req.IsCompleted,
            SortOrder = req.SortOrder
        };
        db.ProjectMilestones.Add(m);
        await db.SaveChangesAsync(ct);
        return Created($"/api/v1/projects/{projectId}/milestones/{m.Id}", new ProjectMilestoneDto(
            m.Id, m.ProjectId, m.Title, m.Description, m.DueDateUtc, m.IsCompleted, m.SortOrder));
    }

    [HttpPut("{projectId:guid}/milestones/{milestoneId:guid}")]
    public async Task<ActionResult<ProjectMilestoneDto>> UpdateMilestone(Guid projectId, Guid milestoneId, [FromBody] UpsertMilestoneRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var m = await db.ProjectMilestones.Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == milestoneId && x.ProjectId == projectId && x.Project.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Milestone not found.");

        m.Title = req.Title.Trim();
        m.Description = req.Description?.Trim() ?? string.Empty;
        m.DueDateUtc = req.DueDateUtc;
        m.IsCompleted = req.IsCompleted;
        m.SortOrder = req.SortOrder;
        await db.SaveChangesAsync(ct);
        return Ok(new ProjectMilestoneDto(m.Id, m.ProjectId, m.Title, m.Description, m.DueDateUtc, m.IsCompleted, m.SortOrder));
    }

    [HttpDelete("{projectId:guid}/milestones/{milestoneId:guid}")]
    public async Task<IActionResult> DeleteMilestone(Guid projectId, Guid milestoneId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var m = await db.ProjectMilestones.Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == milestoneId && x.ProjectId == projectId && x.Project.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Milestone not found.");
        db.ProjectMilestones.Remove(m);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- TASKS ---
    [HttpPost("{projectId:guid}/tasks")]
    public async Task<ActionResult<ProjectTaskDto>> AddTask(Guid projectId, [FromBody] UpsertProjectTaskRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Projects.AnyAsync(p => p.Id == projectId && p.UserId == userId, ct))
            throw new KeyNotFoundException("Project not found.");
        if (req.MilestoneId.HasValue && !await db.ProjectMilestones.AnyAsync(m => m.Id == req.MilestoneId.Value && m.ProjectId == projectId, ct))
            throw new KeyNotFoundException("Milestone not found.");

        var t = new ProjectTask
        {
            ProjectId = projectId,
            MilestoneId = req.MilestoneId,
            Title = req.Title.Trim(),
            IsCompleted = req.IsCompleted,
            SortOrder = req.SortOrder
        };
        db.ProjectTasks.Add(t);
        await db.SaveChangesAsync(ct);
        return Created($"/api/v1/projects/{projectId}/tasks/{t.Id}", new ProjectTaskDto(
            t.Id, t.ProjectId, t.MilestoneId, t.Title, t.IsCompleted, t.SortOrder));
    }

    [HttpPut("{projectId:guid}/tasks/{taskId:guid}")]
    public async Task<ActionResult<ProjectTaskDto>> UpdateTask(Guid projectId, Guid taskId, [FromBody] UpsertProjectTaskRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var t = await db.ProjectTasks.Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == projectId && x.Project.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Task not found.");
        if (req.MilestoneId.HasValue && !await db.ProjectMilestones.AnyAsync(m => m.Id == req.MilestoneId.Value && m.ProjectId == projectId, ct))
            throw new KeyNotFoundException("Milestone not found.");

        t.MilestoneId = req.MilestoneId;
        t.Title = req.Title.Trim();
        t.IsCompleted = req.IsCompleted;
        t.SortOrder = req.SortOrder;
        await db.SaveChangesAsync(ct);
        return Ok(new ProjectTaskDto(t.Id, t.ProjectId, t.MilestoneId, t.Title, t.IsCompleted, t.SortOrder));
    }

    [HttpDelete("{projectId:guid}/tasks/{taskId:guid}")]
    public async Task<IActionResult> DeleteTask(Guid projectId, Guid taskId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var t = await db.ProjectTasks.Include(x => x.Project)
            .FirstOrDefaultAsync(x => x.Id == taskId && x.ProjectId == projectId && x.Project.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Task not found.");
        db.ProjectTasks.Remove(t);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- SKILL LINKS ---
    [HttpPost("{projectId:guid}/skills")]
    public async Task<ActionResult<ProjectDto>> AddSkillLink(Guid projectId, [FromBody] CreateProjectSkillLinkRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        if (!await db.Projects.AnyAsync(p => p.Id == projectId && p.UserId == userId, ct))
            throw new KeyNotFoundException("Project not found.");

        if (!req.CourseId.HasValue && !req.ModuleId.HasValue && !req.TopicId.HasValue)
            throw new DomainException("Link a course, module, or topic to this project.");

        if (req.CourseId.HasValue && !await db.Courses.AnyAsync(c => c.Id == req.CourseId.Value && c.UserId == userId, ct))
            throw new KeyNotFoundException("Course not found.");
        if (req.ModuleId.HasValue && !await db.Modules.Include(m => m.Course).AnyAsync(m => m.Id == req.ModuleId.Value && m.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Module not found.");
        if (req.TopicId.HasValue && !await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course).AnyAsync(t => t.Id == req.TopicId.Value && t.Module.Course.UserId == userId, ct))
            throw new KeyNotFoundException("Topic not found.");

        db.ProjectSkillLinks.Add(new ProjectSkillLink
        {
            ProjectId = projectId,
            CourseId = req.CourseId,
            ModuleId = req.ModuleId,
            TopicId = req.TopicId,
            SkillNote = req.SkillNote?.Trim() ?? string.Empty
        });
        await db.SaveChangesAsync(ct);
        return await GetById(projectId, ct);
    }

    [HttpDelete("{projectId:guid}/skills/{linkId:guid}")]
    public async Task<IActionResult> DeleteSkillLink(Guid projectId, Guid linkId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var link = await db.ProjectSkillLinks.Include(s => s.Project)
            .FirstOrDefaultAsync(s => s.Id == linkId && s.ProjectId == projectId && s.Project.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Skill link not found.");
        db.ProjectSkillLinks.Remove(link);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static ProjectDto MapDto(Project p, Dictionary<Guid, CompetencyStage> comps)
    {
        var taskPct = p.Tasks.Count == 0 ? 0.0 : Math.Round((double)p.Tasks.Count(t => t.IsCompleted) / p.Tasks.Count * 100.0, 1);
        return new ProjectDto(
            p.Id, p.Name, p.Description,
            JsonHelpers.DeserializeStringList(p.TechnologiesJson),
            JsonHelpers.DeserializeStringList(p.SkillsPractisedJson),
            p.GitHubRepoUrl, p.DeploymentUrl, p.Status, p.StartDateUtc, p.CompletionDateUtc,
            p.TechnicalChallenges, p.LessonsLearned,
            p.Milestones.OrderBy(m => m.SortOrder).Select(m => new ProjectMilestoneDto(m.Id, m.ProjectId, m.Title, m.Description, m.DueDateUtc, m.IsCompleted, m.SortOrder)).ToList(),
            p.Tasks.OrderBy(t => t.SortOrder).Select(t => new ProjectTaskDto(t.Id, t.ProjectId, t.MilestoneId, t.Title, t.IsCompleted, t.SortOrder)).ToList(),
            p.SkillLinks.Select(s => new ProjectSkillLinkDto(
                s.Id, s.ProjectId, s.CourseId, s.Course?.Title, s.ModuleId, s.Module?.Title,
                s.TopicId, s.Topic?.Title,
                s.TopicId.HasValue && comps.TryGetValue(s.TopicId.Value, out var st) ? st : null,
                s.SkillNote)).ToList(),
            taskPct, p.CreatedAtUtc, p.UpdatedAtUtc);
    }
}
