using System.ComponentModel.DataAnnotations;
using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record StudySessionDto(
    Guid Id,
    Guid? CourseId,
    string? CourseTitle,
    Guid? TopicId,
    string? TopicTitle,
    StudySessionCategory Category,
    DateTime StartedAtUtc,
    DateTime? EndedAtUtc,
    int DurationMinutes,
    int FocusTargetMinutes,
    bool WasInterrupted,
    string InterruptionNotes,
    string SessionNotes,
    bool IsActive);

public record StartStudySessionRequest(
    Guid? CourseId,
    Guid? TopicId,
    StudySessionCategory Category,
    [Range(5, 180)] int? FocusTargetMinutes,
    string? SessionNotes);

public record StopStudySessionRequest(
    bool WasInterrupted,
    string? InterruptionNotes,
    string? SessionNotes,
    int? OverrideDurationMinutes);

public record LogStudySessionRequest(
    Guid? CourseId,
    Guid? TopicId,
    StudySessionCategory Category,
    [Range(1, 600)] int DurationMinutes,
    DateTime? StartedAtUtc,
    bool WasInterrupted,
    string? InterruptionNotes,
    string? SessionNotes);

public record StudyTimeSummaryDto(
    int TodayMinutes,
    int WeekMinutes,
    int MonthMinutes,
    int AllTimeMinutes,
    int TotalSessions,
    int ProductiveSessions,
    int InterruptedSessions,
    int CurrentStreakDays,
    List<NamedMetricDto> ByCourse,
    List<NamedMetricDto> ByCategory,
    List<DailyStudyMetricDto> Last14Days);

public record NamedMetricDto(string Label, double Value, int Count = 0);
public record DailyStudyMetricDto(string Date, int Minutes, int SessionCount);

public record RevisionItemDto(
    Guid ScheduleId,
    Guid TopicId,
    string TopicTitle,
    Guid CourseId,
    string CourseTitle,
    CompetencyStage CompetencyStage,
    int CurrentStepIndex,
    List<int> IntervalsDays,
    DateTime NextDueAtUtc,
    RevisionStatus Status,
    bool IsDueNow,
    bool IsOverdue,
    int ConsecutivePasses,
    DateTime? LastReviewedAtUtc,
    string RevisionSummaryMarkdown,
    List<QuestionDto> QuickReviewQuestions);

public record SubmitRevisionRequest(
    [Range(1, 5)] int RecallRating,
    RevisionOutcome Outcome,
    string? Notes);

public record UpdateRevisionIntervalsRequest(
    [Required] List<int> IntervalsDays);

public record RevisionLogDto(
    Guid Id,
    Guid TopicId,
    string TopicTitle,
    DateTime ReviewedAtUtc,
    int RecallRating,
    RevisionOutcome Outcome,
    string Notes,
    int IntervalBeforeDays,
    int IntervalAfterDays);

public record ProjectMilestoneDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    string Description,
    DateTime? DueDateUtc,
    bool IsCompleted,
    int SortOrder);

public record ProjectTaskDto(
    Guid Id,
    Guid ProjectId,
    Guid? MilestoneId,
    string Title,
    bool IsCompleted,
    int SortOrder);

public record ProjectSkillLinkDto(
    Guid Id,
    Guid ProjectId,
    Guid? CourseId,
    string? CourseTitle,
    Guid? ModuleId,
    string? ModuleTitle,
    Guid? TopicId,
    string? TopicTitle,
    CompetencyStage? TopicStage,
    string SkillNote);

public record ProjectDto(
    Guid Id,
    string Name,
    string Description,
    List<string> Technologies,
    List<string> SkillsPractised,
    string GitHubRepoUrl,
    string DeploymentUrl,
    ProjectStatus Status,
    DateTime? StartDateUtc,
    DateTime? CompletionDateUtc,
    string TechnicalChallenges,
    string LessonsLearned,
    List<ProjectMilestoneDto> Milestones,
    List<ProjectTaskDto> Tasks,
    List<ProjectSkillLinkDto> SkillLinks,
    double TaskCompletionPercent,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public record UpsertProjectRequest(
    [Required, MaxLength(200)] string Name,
    string? Description,
    List<string>? Technologies,
    List<string>? SkillsPractised,
    [MaxLength(1000)] string? GitHubRepoUrl,
    [MaxLength(1000)] string? DeploymentUrl,
    ProjectStatus Status,
    DateTime? StartDateUtc,
    DateTime? CompletionDateUtc,
    string? TechnicalChallenges,
    string? LessonsLearned);

public record UpsertMilestoneRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    DateTime? DueDateUtc,
    bool IsCompleted,
    int SortOrder);

public record UpsertProjectTaskRequest(
    Guid? MilestoneId,
    [Required, MaxLength(250)] string Title,
    bool IsCompleted,
    int SortOrder);

public record CreateProjectSkillLinkRequest(
    Guid? CourseId,
    Guid? ModuleId,
    Guid? TopicId,
    string? SkillNote);
