using DevPath.Core.Enums;

namespace DevPath.Core.Entities;

public class Project : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TechnologiesJson { get; set; } = "[]";
    public string SkillsPractisedJson { get; set; } = "[]";
    public string GitHubRepoUrl { get; set; } = string.Empty;
    public string DeploymentUrl { get; set; } = string.Empty;
    public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
    public DateTime? StartDateUtc { get; set; }
    public DateTime? CompletionDateUtc { get; set; }
    public string TechnicalChallenges { get; set; } = string.Empty;
    public string LessonsLearned { get; set; } = string.Empty;

    public ICollection<ProjectMilestone> Milestones { get; set; } = new List<ProjectMilestone>();
    public ICollection<ProjectTask> Tasks { get; set; } = new List<ProjectTask>();
    public ICollection<ProjectSkillLink> SkillLinks { get; set; } = new List<ProjectSkillLink>();
}

public class ProjectMilestone : BaseEntity
{
    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? DueDateUtc { get; set; }
    public bool IsCompleted { get; set; }
    public int SortOrder { get; set; }

    public ICollection<ProjectTask> Tasks { get; set; } = new List<ProjectTask>();
}

public class ProjectTask : BaseEntity
{
    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public Guid? MilestoneId { get; set; }
    public ProjectMilestone? Milestone { get; set; }

    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public int SortOrder { get; set; }
}

public class ProjectSkillLink : BaseEntity
{
    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public Guid? CourseId { get; set; }
    public Course? Course { get; set; }

    public Guid? ModuleId { get; set; }
    public Module? Module { get; set; }

    public Guid? TopicId { get; set; }
    public Topic? Topic { get; set; }

    public string SkillNote { get; set; } = string.Empty;
}
