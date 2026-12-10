using DevPath.Core.Enums;

namespace DevPath.Core.Entities;

public class StudySession : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid? CourseId { get; set; }
    public Course? Course { get; set; }

    public Guid? TopicId { get; set; }
    public Topic? Topic { get; set; }

    public StudySessionCategory Category { get; set; } = StudySessionCategory.Learning;
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAtUtc { get; set; }
    public int DurationMinutes { get; set; }
    public int FocusTargetMinutes { get; set; } = 25;
    public bool WasInterrupted { get; set; }
    public string InterruptionNotes { get; set; } = string.Empty;
    public string SessionNotes { get; set; } = string.Empty;
}

public class RevisionSchedule : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public int CurrentStepIndex { get; set; }
    public string IntervalsDaysJson { get; set; } = "[1,3,7,14,30]";
    public DateTime NextDueAtUtc { get; set; } = DateTime.UtcNow.AddDays(1);
    public RevisionStatus Status { get; set; } = RevisionStatus.Active;
    public int ConsecutivePasses { get; set; }
    public DateTime? LastReviewedAtUtc { get; set; }

    public ICollection<RevisionLog> Logs { get; set; } = new List<RevisionLog>();
}

public class RevisionLog : BaseEntity
{
    public Guid RevisionScheduleId { get; set; }
    public RevisionSchedule RevisionSchedule { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public DateTime ReviewedAtUtc { get; set; } = DateTime.UtcNow;
    public int RecallRating { get; set; } // 1-5
    public RevisionOutcome Outcome { get; set; } = RevisionOutcome.Passed;
    public string Notes { get; set; } = string.Empty;
    public int IntervalBeforeDays { get; set; }
    public int IntervalAfterDays { get; set; }
}
