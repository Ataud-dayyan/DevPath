using System.ComponentModel.DataAnnotations;
using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record TopicCompetencyDto(
    Guid TopicId,
    string TopicTitle,
    CompetencyStage ComputedStage,
    CompetencyStage EffectiveStage,
    bool IsVerifiedMastered,
    bool HasManualOverride,
    CompetencyStage? ManualOverrideStage,
    string ManualOverrideReason,
    DateTime? ManualOverrideAtUtc,
    bool LearningCompleted,
    bool PracticalCompleted,
    bool AssessmentPassed,
    double? BestAssessmentScorePercent,
    bool IndependentImplementationCompleted,
    bool TeachBackCompleted,
    string TeachBackText,
    int ConfidenceRating,
    double MasteryCompletionPercent,
    List<string> MetRequirements,
    List<string> MissingRequirements,
    DateTime? LastRevisionAtUtc,
    DateTime? VerifiedMasteredAtUtc);

public record SubmitTeachBackRequest(
    [Required] string TeachBackText,
    [Range(1, 5)] int? ConfidenceRating);

public record UpdateConfidenceRequest(
    [Range(1, 5)] int ConfidenceRating);

public record ManualMasteryOverrideRequest(
    CompetencyStage? OverrideStage,
    [Required, MinLength(5), MaxLength(500)] string Reason);
