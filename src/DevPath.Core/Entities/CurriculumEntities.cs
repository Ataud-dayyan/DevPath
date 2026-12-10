using DevPath.Core.Enums;

namespace DevPath.Core.Entities;

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}

public class Technology : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public TechnologyKind Kind { get; set; } = TechnologyKind.Language;
    public string Description { get; set; } = string.Empty;
}

public class LearningPath : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TargetDiscipline { get; set; } = string.Empty;
    public double EstimatedHours { get; set; }
    public string CompletionCriteria { get; set; } = "Complete all required courses and demonstrate mastery on core topics.";
    public bool IsArchived { get; set; }

    public ICollection<LearningPathCourse> PathCourses { get; set; } = new List<LearningPathCourse>();
}

public class Course : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Beginner;
    public string Technology { get; set; } = string.Empty;
    public string LearningObjectivesJson { get; set; } = "[]";
    public string Prerequisites { get; set; } = string.Empty;
    public double EstimatedHours { get; set; }
    public CourseStatus Status { get; set; } = CourseStatus.NotStarted;
    public DateTime? StartDateUtc { get; set; }
    public DateTime? CompletionDateUtc { get; set; }
    public string PersonalNotes { get; set; } = string.Empty;
    public string DefaultMasteryRulesJson { get; set; } = string.Empty;
    public bool IsArchived { get; set; }

    public ICollection<LearningPathCourse> LearningPathCourses { get; set; } = new List<LearningPathCourse>();
    public ICollection<Module> Modules { get; set; } = new List<Module>();
    public ICollection<CourseEnrolment> Enrolments { get; set; } = new List<CourseEnrolment>();
    public ICollection<LearningResource> Resources { get; set; } = new List<LearningResource>();
    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
}

public class LearningPathCourse : BaseEntity
{
    public Guid LearningPathId { get; set; }
    public LearningPath LearningPath { get; set; } = null!;

    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public int SortOrder { get; set; }
    public bool IsRequired { get; set; } = true;
    public Guid? PrerequisiteCourseId { get; set; }
    public Course? PrerequisiteCourse { get; set; }
}

public class Module : BaseEntity
{
    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string LearningObjectivesJson { get; set; } = "[]";
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Beginner;
    public int EstimatedMinutes { get; set; } = 60;
    public int SortOrder { get; set; }
    public bool IsRequired { get; set; } = true;
    public string Notes { get; set; } = string.Empty;

    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
}

public class Topic : BaseEntity
{
    public Guid ModuleId { get; set; }
    public Module Module { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string LearningObjectivesJson { get; set; } = "[]";
    public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Beginner;
    public TopicTier Tier { get; set; } = TopicTier.Essential;
    public int EstimatedMinutes { get; set; } = 45;
    public int SortOrder { get; set; }
    public bool IsRequired { get; set; } = true;
    public string MasteryRulesJson { get; set; } = string.Empty;
    public string PersonalNotes { get; set; } = string.Empty;
    public string RevisionSummaryMarkdown { get; set; } = string.Empty;

    public ICollection<Lesson> Lessons { get; set; } = new List<Lesson>();
    public ICollection<LearningResource> Resources { get; set; } = new List<LearningResource>();
    public ICollection<TopicCompetency> Competencies { get; set; } = new List<TopicCompetency>();
    public ICollection<Assessment> Assessments { get; set; } = new List<Assessment>();
    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<CodingExercise> CodingExercises { get; set; } = new List<CodingExercise>();
    public ICollection<TopicPrerequisite> Prerequisites { get; set; } = new List<TopicPrerequisite>();
    public ICollection<TopicPrerequisite> DependentTopics { get; set; } = new List<TopicPrerequisite>();
}

public class TopicPrerequisite : BaseEntity
{
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public Guid PrerequisiteTopicId { get; set; }
    public Topic PrerequisiteTopic { get; set; } = null!;
}

public class Lesson : BaseEntity
{
    public Guid TopicId { get; set; }
    public Topic Topic { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public LessonType LessonType { get; set; } = LessonType.ConceptualExplanation;
    public string Summary { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public int EstimatedMinutes { get; set; } = 20;
    public string ExternalUrl { get; set; } = string.Empty;

    public ICollection<LessonSection> Sections { get; set; } = new List<LessonSection>();
    public ICollection<LessonCompletion> Completions { get; set; } = new List<LessonCompletion>();
    public ICollection<LearningResource> Resources { get; set; } = new List<LearningResource>();
}

public class LessonSection : BaseEntity
{
    public Guid LessonId { get; set; }
    public Lesson Lesson { get; set; } = null!;

    public int SortOrder { get; set; }
    public LessonSectionType SectionType { get; set; } = LessonSectionType.Explanation;
    public string Title { get; set; } = string.Empty;
    public string ContentMarkdown { get; set; } = string.Empty;
    public string CodeSnippet { get; set; } = string.Empty;
    public string CodeLanguage { get; set; } = "csharp";
    public string ExpectedOutput { get; set; } = string.Empty;
    public string DiagramMermaid { get; set; } = string.Empty;
    public string InteractivePayloadJson { get; set; } = string.Empty;
}

public class LearningResource : BaseEntity
{
    public Guid? CourseId { get; set; }
    public Course? Course { get; set; }

    public Guid? TopicId { get; set; }
    public Topic? Topic { get; set; }

    public Guid? LessonId { get; set; }
    public Lesson? Lesson { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string ResourceType { get; set; } = "Documentation";
    public string RecommendationReason { get; set; } = string.Empty;
    public bool IsRequired { get; set; }
}

public class CourseEnrolment : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid CourseId { get; set; }
    public Course Course { get; set; } = null!;

    public CourseStatus Status { get; set; } = CourseStatus.Active;
    public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}

public class LessonCompletion : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid LessonId { get; set; }
    public Lesson Lesson { get; set; } = null!;

    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
}
