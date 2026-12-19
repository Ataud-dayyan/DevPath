namespace DevPath.Core.Entities;

public class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime? EmailVerifiedAtUtc { get; set; }

    // Personalizable productivity and retention settings
    public int FocusDurationMinutes { get; set; } = 25;
    public int BreakDurationMinutes { get; set; } = 5;
    public string RevisionIntervalsJson { get; set; } = "[1,3,7,14,30]";
    public string ThemePreference { get; set; } = "dark";

    public ICollection<LearningPath> LearningPaths { get; set; } = new List<LearningPath>();
    public ICollection<Course> Courses { get; set; } = new List<Course>();
    public ICollection<CourseEnrolment> Enrolments { get; set; } = new List<CourseEnrolment>();
    public ICollection<TopicCompetency> TopicCompetencies { get; set; } = new List<TopicCompetency>();
    public ICollection<StudySession> StudySessions { get; set; } = new List<StudySession>();
    public ICollection<DebuggingRecord> DebuggingRecords { get; set; } = new List<DebuggingRecord>();
    public ICollection<Project> Projects { get; set; } = new List<Project>();
}
