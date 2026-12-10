using DevPath.Core.Enums;

namespace DevPath.Core.Entities;

public class Assessment : BaseEntity
{
    public Guid? CourseId { get; set; }
    public Course? Course { get; set; }

    public Guid? TopicId { get; set; }
    public Topic? Topic { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double PassingScorePercent { get; set; } = 75.0;
    public int? TimeLimitMinutes { get; set; }
    public int? QuestionCountToDraw { get; set; }
    public bool RandomizeQuestions { get; set; } = true;
    public bool IsDiagnosticPlacement { get; set; }

    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<AssessmentAttempt> Attempts { get; set; } = new List<AssessmentAttempt>();
}

public class Question : BaseEntity
{
    public Guid? AssessmentId { get; set; }
    public Assessment? Assessment { get; set; }

    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public QuestionType QuestionType { get; set; } = QuestionType.MultipleChoice;
    public string PromptMarkdown { get; set; } = string.Empty;
    public string CodeSnippet { get; set; } = string.Empty;
    public string CodeLanguage { get; set; } = "csharp";
    public string ReferenceAnswer { get; set; } = string.Empty;
    public string ExplanationMarkdown { get; set; } = string.Empty;
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Beginner;
    public double Points { get; set; } = 1.0;
    public bool RequiresManualGrading { get; set; }

    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}

public class QuestionOption : BaseEntity
{
    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public string Label { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int SortOrder { get; set; }
}

public class AssessmentAttempt : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SubmittedAtUtc { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public double ScorePercent { get; set; }
    public double TotalPointsEarned { get; set; }
    public double TotalPointsPossible { get; set; }
    public bool Passed { get; set; }
    public string WeakTopicIdsJson { get; set; } = "[]";

    public ICollection<AttemptAnswer> Answers { get; set; } = new List<AttemptAnswer>();
}

public class AttemptAnswer : BaseEntity
{
    public Guid AttemptId { get; set; }
    public AssessmentAttempt Attempt { get; set; } = null!;

    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public string SelectedOptionIdsJson { get; set; } = "[]";
    public string TextResponse { get; set; } = string.Empty;
    public bool? IsCorrect { get; set; }
    public double? PointsAwarded { get; set; }
    public string ReviewerFeedback { get; set; } = string.Empty;
    public DateTime? EvaluatedAtUtc { get; set; }
}
