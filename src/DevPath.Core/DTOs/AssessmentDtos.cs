using System.ComponentModel.DataAnnotations;
using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record AssessmentSummaryDto(
    Guid Id,
    Guid? CourseId,
    string? CourseTitle,
    Guid? TopicId,
    string? TopicTitle,
    string Title,
    string Description,
    double PassingScorePercent,
    int? TimeLimitMinutes,
    int? QuestionCountToDraw,
    bool RandomizeQuestions,
    bool IsDiagnosticPlacement,
    int TotalQuestionsInBank,
    int AttemptCount,
    double? BestScorePercent,
    bool HasPassed);

public record CreateAssessmentRequest(
    Guid? CourseId,
    Guid? TopicId,
    [Required, MaxLength(220)] string Title,
    string? Description,
    [Range(1, 100)] double PassingScorePercent = 75.0,
    [Range(1, 300)] int? TimeLimitMinutes = null,
    [Range(1, 200)] int? QuestionCountToDraw = null,
    bool RandomizeQuestions = true,
    bool IsDiagnosticPlacement = false);

public record QuestionOptionDto(Guid Id, string Label, int SortOrder, bool? IsCorrect = null);

public record QuestionOptionInput(
    [Required, MaxLength(500)] string Label,
    bool IsCorrect,
    int SortOrder);

public record QuestionDto(
    Guid Id,
    Guid? AssessmentId,
    Guid TopicId,
    string TopicTitle,
    QuestionType QuestionType,
    string PromptMarkdown,
    string CodeSnippet,
    string CodeLanguage,
    DifficultyLevel Difficulty,
    double Points,
    bool RequiresManualGrading,
    List<QuestionOptionDto> Options,
    string? ReferenceAnswer = null,
    string? ExplanationMarkdown = null);

public record CreateQuestionRequest(
    Guid? AssessmentId,
    [Required] Guid TopicId,
    QuestionType QuestionType,
    [Required] string PromptMarkdown,
    string? CodeSnippet,
    [MaxLength(40)] string? CodeLanguage,
    string? ReferenceAnswer,
    string? ExplanationMarkdown,
    DifficultyLevel Difficulty = DifficultyLevel.Beginner,
    [Range(0.5, 100)] double Points = 1.0,
    bool? RequiresManualGrading = null,
    List<QuestionOptionInput>? Options = null);

// Returned when starting an attempt — strictly omits IsCorrect, ReferenceAnswer, and ExplanationMarkdown!
public record AttemptQuestionViewDto(
    Guid QuestionId,
    Guid TopicId,
    string TopicTitle,
    QuestionType QuestionType,
    string PromptMarkdown,
    string CodeSnippet,
    string CodeLanguage,
    DifficultyLevel Difficulty,
    double Points,
    bool RequiresManualGrading,
    List<QuestionOptionDto> Options);

public record ActiveAttemptDto(
    Guid AttemptId,
    Guid AssessmentId,
    string AssessmentTitle,
    double PassingScorePercent,
    int? TimeLimitMinutes,
    DateTime StartedAtUtc,
    List<AttemptQuestionViewDto> Questions);

public record SubmitAnswerInput(
    [Required] Guid QuestionId,
    List<Guid>? SelectedOptionIds,
    string? TextResponse);

public record SubmitAttemptRequest(
    [Required] List<SubmitAnswerInput> Answers);

public record GradeAnswerInput(
    [Required] Guid AttemptAnswerId,
    bool IsCorrect,
    [Range(0, 100)] double PointsAwarded,
    string? ReviewerFeedback);

public record ManualGradeAttemptRequest(
    [Required] List<GradeAnswerInput> Grades);

public record AttemptAnswerResultDto(
    Guid AttemptAnswerId,
    Guid QuestionId,
    Guid TopicId,
    string TopicTitle,
    QuestionType QuestionType,
    string PromptMarkdown,
    string CodeSnippet,
    double MaxPoints,
    bool RequiresManualGrading,
    List<Guid> SelectedOptionIds,
    string TextResponse,
    bool? IsCorrect,
    double? PointsAwarded,
    string ReviewerFeedback,
    string ReferenceAnswer,
    string ExplanationMarkdown,
    List<QuestionOptionDto> OptionsWithKey);

public record PlacementStageRecommendationDto(
    string StageTitle,
    Guid? CourseId,
    double AccuracyPercent,
    int QuestionsTotal,
    int QuestionsCorrect,
    string Recommendation, // StartHere | ReviewRecommended | TargetedRefresh | ReadyToSkip
    string EvaluationNote = "");

public record PlacementRefreshTopicDto(
    Guid TopicId,
    Guid CourseId,
    string StageTitle,
    string TopicTitle,
    int MissedCount);

public record AssessmentAttemptResultDto(
    Guid AttemptId,
    Guid AssessmentId,
    string AssessmentTitle,
    bool IsDiagnosticPlacement,
    DateTime StartedAtUtc,
    DateTime? SubmittedAtUtc,
    AttemptStatus Status,
    double ScorePercent,
    double PassingScorePercent,
    double TotalPointsEarned,
    double TotalPointsPossible,
    bool Passed,
    string? RecommendedStartingStage,
    string? PlacementSummary,
    List<PlacementStageRecommendationDto> PlacementBreakdown,
    List<PlacementRefreshTopicDto> TargetedRefreshTopics,
    List<WeakTopicSummaryDto> WeakTopics,
    List<AttemptAnswerResultDto> Answers);

public record WeakTopicSummaryDto(Guid TopicId, string TopicTitle, double AccuracyPercent, int IncorrectCount);
