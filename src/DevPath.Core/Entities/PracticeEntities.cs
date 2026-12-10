using DevPath.Core.Enums;

namespace DevPath.Core.Entities;

public class CodingExercise : BaseEntity
{
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public CodingExerciseCategory Category { get; set; } = CodingExerciseCategory.BuildFromScratch;
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Beginner;
    public string InstructionsMarkdown { get; set; } = string.Empty;
    public string StarterCode { get; set; } = string.Empty;
    public string CodeLanguage { get; set; } = "csharp";
    public string AcceptanceCriteriaJson { get; set; } = "[]";
    public bool IsIndependentChallenge { get; set; }

    public ICollection<ExerciseSubmission> Submissions { get; set; } = new List<ExerciseSubmission>();
}

public class ExerciseSubmission : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid CodingExerciseId { get; set; }
    public CodingExercise CodingExercise { get; set; } = null!;

    public string ApproachNotes { get; set; } = string.Empty;
    public string RepoOrCommitUrl { get; set; } = string.Empty;
    public string SubmittedCode { get; set; } = string.Empty;
    public ExerciseOutcome Outcome { get; set; } = ExerciseOutcome.InProgress;
    public string DifficultiesNotes { get; set; } = string.Empty;
    public bool CompletedIndependently { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
}

public class DebuggingRecord : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid? TopicId { get; set; }
    public Topic? Topic { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Language { get; set; } = "C#";
    public string Framework { get; set; } = ".NET";
    public string ErrorCategory { get; set; } = "Runtime Exception";
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Beginner;

    public string ProblemDescription { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string CodeLocation { get; set; } = string.Empty;
    public string InitialHypothesis { get; set; } = string.Empty;
    public string InvestigationSteps { get; set; } = string.Empty;
    public string RootCause { get; set; } = string.Empty;
    public string Solution { get; set; } = string.Empty;
    public string LessonsLearned { get; set; } = string.Empty;
    public bool UsedExternalAssistance { get; set; }
    public bool Resolved { get; set; } = true;
}
