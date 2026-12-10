using System.ComponentModel.DataAnnotations;
using DevPath.Core.Entities;
using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record ModuleSummaryDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string Description,
    List<string> LearningObjectives,
    DifficultyLevel Difficulty,
    int EstimatedMinutes,
    int SortOrder,
    bool IsRequired,
    string Notes,
    int TopicCount,
    int MasteredTopicCount,
    double ProgressPercent,
    List<TopicSummaryDto> Topics);

public record CreateModuleRequest(
    [Required] Guid CourseId,
    [Required, MaxLength(200)] string Title,
    string? Description,
    List<string>? LearningObjectives,
    DifficultyLevel Difficulty,
    [Range(5, 5000)] int EstimatedMinutes,
    int SortOrder,
    bool IsRequired = true,
    string? Notes = null);

public record UpdateModuleRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    List<string>? LearningObjectives,
    DifficultyLevel Difficulty,
    [Range(5, 5000)] int EstimatedMinutes,
    int SortOrder,
    bool IsRequired,
    string? Notes);

public record TopicSummaryDto(
    Guid Id,
    Guid ModuleId,
    string ModuleTitle,
    Guid CourseId,
    string CourseTitle,
    string Title,
    string Description,
    DifficultyLevel Difficulty,
    TopicTier Tier,
    int EstimatedMinutes,
    int SortOrder,
    bool IsRequired,
    int LessonCount,
    int CompletedLessonCount,
    int ExerciseCount,
    int AssessmentCount,
    CompetencyStage EffectiveStage,
    CompetencyStage ComputedStage,
    bool HasManualOverride,
    double MasteryCompletionPercent);

public record TopicPrerequisiteDto(Guid PrerequisiteTopicId, string Title, CompetencyStage Stage);

public record TopicDetailDto(
    Guid Id,
    Guid ModuleId,
    string ModuleTitle,
    Guid CourseId,
    string CourseTitle,
    string Title,
    string Description,
    List<string> LearningObjectives,
    DifficultyLevel Difficulty,
    TopicTier Tier,
    int EstimatedMinutes,
    int SortOrder,
    bool IsRequired,
    MasteryRules MasteryRules,
    string PersonalNotes,
    string RevisionSummaryMarkdown,
    List<TopicPrerequisiteDto> Prerequisites,
    List<LessonDto> Lessons,
    List<LearningResourceDto> Resources,
    TopicCompetencyDto Competency,
    List<CodingExerciseSummaryDto> CodingExercises,
    List<AssessmentSummaryDto> Assessments);

public record CreateTopicRequest(
    [Required] Guid ModuleId,
    [Required, MaxLength(200)] string Title,
    string? Description,
    List<string>? LearningObjectives,
    DifficultyLevel Difficulty,
    [Range(5, 2000)] int EstimatedMinutes,
    int SortOrder,
    bool IsRequired = true,
    TopicTier Tier = TopicTier.Essential,
    MasteryRules? MasteryRules = null,
    string? PersonalNotes = null,
    string? RevisionSummaryMarkdown = null,
    List<Guid>? PrerequisiteTopicIds = null);

public record UpdateTopicRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    List<string>? LearningObjectives,
    DifficultyLevel Difficulty,
    [Range(5, 2000)] int EstimatedMinutes,
    int SortOrder,
    bool IsRequired,
    MasteryRules? MasteryRules,
    string? PersonalNotes,
    string? RevisionSummaryMarkdown,
    List<Guid>? PrerequisiteTopicIds,
    TopicTier Tier = TopicTier.Essential);

public record LessonSectionDto(
    Guid Id,
    Guid LessonId,
    int SortOrder,
    LessonSectionType SectionType,
    string Title,
    string ContentMarkdown,
    string CodeSnippet,
    string CodeLanguage,
    string ExpectedOutput,
    string DiagramMermaid,
    string InteractivePayloadJson);

public record UpsertLessonSectionRequest(
    [Required] Guid LessonId,
    int SortOrder,
    LessonSectionType SectionType,
    [Required, MaxLength(220)] string Title,
    string? ContentMarkdown,
    string? CodeSnippet,
    [MaxLength(40)] string? CodeLanguage,
    string? ExpectedOutput,
    string? DiagramMermaid,
    string? InteractivePayloadJson);

public record CheckKnowledgeRequest(
    [Range(0, 50)] int SelectedIndex);

public record KnowledgeCheckResultDto(
    Guid LessonSectionId,
    bool IsCorrect,
    int SelectedIndex,
    int? CorrectIndex,
    string Feedback);

public record LessonDto(
    Guid Id,
    Guid TopicId,
    string Title,
    LessonType LessonType,
    string Summary,
    int SortOrder,
    int EstimatedMinutes,
    string ExternalUrl,
    bool IsCompleted,
    DateTime? CompletedAtUtc,
    List<LessonSectionDto> Sections,
    List<LearningResourceDto> Resources);

public record CreateLessonRequest(
    [Required] Guid TopicId,
    [Required, MaxLength(220)] string Title,
    LessonType LessonType,
    string? Summary,
    int SortOrder,
    [Range(1, 600)] int EstimatedMinutes,
    [MaxLength(1000)] string? ExternalUrl);

public record UpdateLessonRequest(
    [Required, MaxLength(220)] string Title,
    LessonType LessonType,
    string? Summary,
    int SortOrder,
    [Range(1, 600)] int EstimatedMinutes,
    [MaxLength(1000)] string? ExternalUrl);

public record LearningResourceDto(
    Guid Id,
    Guid? CourseId,
    Guid? TopicId,
    Guid? LessonId,
    string Title,
    string Provider,
    string Url,
    string ResourceType,
    string RecommendationReason,
    bool IsRequired);

public record CreateLearningResourceRequest(
    Guid? CourseId,
    Guid? TopicId,
    Guid? LessonId,
    [Required, MaxLength(250)] string Title,
    [MaxLength(150)] string? Provider,
    [Required, Url, MaxLength(1000)] string Url,
    [MaxLength(80)] string? ResourceType,
    string? RecommendationReason,
    bool IsRequired);
