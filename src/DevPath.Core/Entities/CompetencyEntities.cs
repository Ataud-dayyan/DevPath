using DevPath.Core.Enums;

namespace DevPath.Core.Entities;

public class MasteryRules
{
    public bool RequireLearningComplete { get; set; } = true;
    public bool RequirePracticalExercise { get; set; } = true;
    public bool RequireAssessmentPass { get; set; } = true;
    public double MinimumAssessmentScorePercent { get; set; } = 75.0;
    public bool RequireIndependentImplementation { get; set; } = true;
    public bool RequireTeachBack { get; set; } = true;
    public int MinimumTeachBackWords { get; set; } = 25;
}

public class TopicCompetency : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public CompetencyStage Stage { get; set; } = CompetencyStage.NotStarted;

    // Separate verifiable competency evidence flags
    public bool LearningCompleted { get; set; }
    public bool PracticalCompleted { get; set; }
    public bool AssessmentPassed { get; set; }
    public double? BestAssessmentScorePercent { get; set; }
    public bool IndependentImplementationCompleted { get; set; }
    public bool TeachBackCompleted { get; set; }
    public string TeachBackText { get; set; } = string.Empty;
    public int ConfidenceRating { get; set; } // 0 = unset, 1-5 scale

    // Manual override kept strictly separate from verified mastery
    public CompetencyStage? ManualOverrideStage { get; set; }
    public string ManualOverrideReason { get; set; } = string.Empty;
    public DateTime? ManualOverrideAtUtc { get; set; }

    public DateTime? LastRevisionAtUtc { get; set; }
    public DateTime? VerifiedMasteredAtUtc { get; set; }

    public CompetencyStage EffectiveStage => ManualOverrideStage ?? Stage;
    public bool IsVerifiedMastered => Stage == CompetencyStage.Mastered;
}
