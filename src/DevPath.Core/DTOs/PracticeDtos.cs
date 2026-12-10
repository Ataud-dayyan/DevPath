using System.ComponentModel.DataAnnotations;
using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record CodingExerciseSummaryDto(
    Guid Id,
    Guid TopicId,
    string TopicTitle,
    Guid CourseId,
    string CourseTitle,
    string Title,
    CodingExerciseCategory Category,
    DifficultyLevel Difficulty,
    string InstructionsMarkdown,
    string StarterCode,
    string CodeLanguage,
    List<string> AcceptanceCriteria,
    bool IsIndependentChallenge,
    int SubmissionCount,
    ExerciseOutcome? LatestOutcome,
    bool HasPassedIndependently);

public record CreateCodingExerciseRequest(
    [Required] Guid TopicId,
    [Required, MaxLength(220)] string Title,
    CodingExerciseCategory Category,
    DifficultyLevel Difficulty,
    [Required] string InstructionsMarkdown,
    string? StarterCode,
    [MaxLength(40)] string? CodeLanguage,
    List<string>? AcceptanceCriteria,
    bool IsIndependentChallenge);

public record ExerciseSubmissionDto(
    Guid Id,
    Guid CodingExerciseId,
    string ExerciseTitle,
    Guid TopicId,
    string TopicTitle,
    string ApproachNotes,
    string RepoOrCommitUrl,
    string SubmittedCode,
    ExerciseOutcome Outcome,
    string DifficultiesNotes,
    bool CompletedIndependently,
    DateTime SubmittedAtUtc);

public record CreateExerciseSubmissionRequest(
    [Required] Guid CodingExerciseId,
    string? ApproachNotes,
    [MaxLength(1000)] string? RepoOrCommitUrl,
    string? SubmittedCode,
    ExerciseOutcome Outcome,
    string? DifficultiesNotes,
    bool CompletedIndependently);

public record DebuggingRecordDto(
    Guid Id,
    Guid? TopicId,
    string? TopicTitle,
    string Title,
    string Language,
    string Framework,
    string ErrorCategory,
    DifficultyLevel Difficulty,
    string ProblemDescription,
    string ErrorMessage,
    string CodeLocation,
    string InitialHypothesis,
    string InvestigationSteps,
    string RootCause,
    string Solution,
    string LessonsLearned,
    bool UsedExternalAssistance,
    bool Resolved,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public record UpsertDebuggingRecordRequest(
    Guid? TopicId,
    [Required, MaxLength(220)] string Title,
    [Required, MaxLength(80)] string Language,
    [MaxLength(80)] string? Framework,
    [Required, MaxLength(100)] string ErrorCategory,
    DifficultyLevel Difficulty,
    [Required] string ProblemDescription,
    string? ErrorMessage,
    string? CodeLocation,
    string? InitialHypothesis,
    string? InvestigationSteps,
    string? RootCause,
    string? Solution,
    string? LessonsLearned,
    bool UsedExternalAssistance,
    bool Resolved);
