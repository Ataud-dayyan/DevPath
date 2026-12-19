using DevPath.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Infrastructure.Data;

public class DevPathDbContext(DbContextOptions<DevPathDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<EmailLoginToken> EmailLoginTokens => Set<EmailLoginToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Technology> Technologies => Set<Technology>();
    public DbSet<LearningPath> LearningPaths => Set<LearningPath>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<LearningPathCourse> LearningPathCourses => Set<LearningPathCourse>();
    public DbSet<Module> Modules => Set<Module>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<TopicPrerequisite> TopicPrerequisites => Set<TopicPrerequisite>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<LessonSection> LessonSections => Set<LessonSection>();
    public DbSet<LearningResource> LearningResources => Set<LearningResource>();
    public DbSet<CourseEnrolment> CourseEnrolments => Set<CourseEnrolment>();
    public DbSet<LessonCompletion> LessonCompletions => Set<LessonCompletion>();
    public DbSet<TopicCompetency> TopicCompetencies => Set<TopicCompetency>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<AssessmentAttempt> AssessmentAttempts => Set<AssessmentAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<CodingExercise> CodingExercises => Set<CodingExercise>();
    public DbSet<ExerciseSubmission> ExerciseSubmissions => Set<ExerciseSubmission>();
    public DbSet<DebuggingRecord> DebuggingRecords => Set<DebuggingRecord>();
    public DbSet<StudySession> StudySessions => Set<StudySession>();
    public DbSet<RevisionSchedule> RevisionSchedules => Set<RevisionSchedule>();
    public DbSet<RevisionLog> RevisionLogs => Set<RevisionLog>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMilestone> ProjectMilestones => Set<ProjectMilestone>();
    public DbSet<ProjectTask> ProjectTasks => Set<ProjectTask>();
    public DbSet<ProjectSkillLink> ProjectSkillLinks => Set<ProjectSkillLink>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CreatedAtUtc == default) entry.Entity.CreatedAtUtc = now;
                entry.Entity.UpdatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.HasIndex(u => u.Username).IsUnique();
            e.Property(u => u.Email).HasMaxLength(256).IsRequired();
            e.Property(u => u.Username).HasMaxLength(100).IsRequired();
            e.Property(u => u.DisplayName).HasMaxLength(150);
            e.Property(u => u.ThemePreference).HasMaxLength(20);
        });

        modelBuilder.Entity<EmailLoginToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => new { t.Email, t.CreatedAtUtc });
            e.Property(t => t.Email).HasMaxLength(256).IsRequired();
            e.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(t => t.RequestedIp).HasMaxLength(64);
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Slug).IsUnique();
            e.Property(c => c.Name).HasMaxLength(120).IsRequired();
            e.Property(c => c.Slug).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<Technology>(e =>
        {
            e.HasIndex(t => new { t.Name, t.Kind }).IsUnique();
            e.Property(t => t.Name).HasMaxLength(120).IsRequired();
        });

        modelBuilder.Entity<LearningPath>(e =>
        {
            e.Property(p => p.Title).HasMaxLength(200).IsRequired();
            e.HasOne(p => p.User).WithMany(u => u.LearningPaths).HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Course>(e =>
        {
            e.Property(c => c.Title).HasMaxLength(200).IsRequired();
            e.Property(c => c.Technology).HasMaxLength(120);
            e.HasIndex(c => new { c.UserId, c.Status, c.IsArchived });
            e.HasOne(c => c.User).WithMany(u => u.Courses).HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Category).WithMany(cat => cat.Courses).HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<LearningPathCourse>(e =>
        {
            e.HasIndex(lpc => new { lpc.LearningPathId, lpc.CourseId }).IsUnique();
            e.HasOne(lpc => lpc.LearningPath).WithMany(p => p.PathCourses).HasForeignKey(lpc => lpc.LearningPathId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(lpc => lpc.Course).WithMany(c => c.LearningPathCourses).HasForeignKey(lpc => lpc.CourseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(lpc => lpc.PrerequisiteCourse).WithMany().HasForeignKey(lpc => lpc.PrerequisiteCourseId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Module>(e =>
        {
            e.Property(m => m.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(m => new { m.CourseId, m.SortOrder });
            e.HasOne(m => m.Course).WithMany(c => c.Modules).HasForeignKey(m => m.CourseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Topic>(e =>
        {
            e.Property(t => t.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(t => new { t.ModuleId, t.SortOrder });
            e.HasOne(t => t.Module).WithMany(m => m.Topics).HasForeignKey(t => t.ModuleId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TopicPrerequisite>(e =>
        {
            e.HasIndex(tp => new { tp.TopicId, tp.PrerequisiteTopicId }).IsUnique();
            e.HasOne(tp => tp.Topic).WithMany(t => t.Prerequisites).HasForeignKey(tp => tp.TopicId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(tp => tp.PrerequisiteTopic).WithMany(t => t.DependentTopics).HasForeignKey(tp => tp.PrerequisiteTopicId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Lesson>(e =>
        {
            e.Property(l => l.Title).HasMaxLength(220).IsRequired();
            e.HasIndex(l => new { l.TopicId, l.SortOrder });
            e.HasOne(l => l.Topic).WithMany(t => t.Lessons).HasForeignKey(l => l.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LessonSection>(e =>
        {
            e.Property(s => s.Title).HasMaxLength(220);
            e.Property(s => s.CodeLanguage).HasMaxLength(40);
            e.HasIndex(s => new { s.LessonId, s.SortOrder });
            e.HasOne(s => s.Lesson).WithMany(l => l.Sections).HasForeignKey(s => s.LessonId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LearningResource>(e =>
        {
            e.Property(r => r.Title).HasMaxLength(250).IsRequired();
            e.Property(r => r.Url).HasMaxLength(1000).IsRequired();
            e.HasOne(r => r.Course).WithMany(c => c.Resources).HasForeignKey(r => r.CourseId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(r => r.Topic).WithMany(t => t.Resources).HasForeignKey(r => r.TopicId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(r => r.Lesson).WithMany(l => l.Resources).HasForeignKey(r => r.LessonId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CourseEnrolment>(e =>
        {
            e.HasIndex(ce => new { ce.UserId, ce.CourseId }).IsUnique();
            e.HasOne(ce => ce.User).WithMany(u => u.Enrolments).HasForeignKey(ce => ce.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(ce => ce.Course).WithMany(c => c.Enrolments).HasForeignKey(ce => ce.CourseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LessonCompletion>(e =>
        {
            e.HasIndex(lc => new { lc.UserId, lc.LessonId }).IsUnique();
            e.HasOne(lc => lc.User).WithMany().HasForeignKey(lc => lc.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(lc => lc.Lesson).WithMany(l => l.Completions).HasForeignKey(lc => lc.LessonId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TopicCompetency>(e =>
        {
            e.HasIndex(tc => new { tc.UserId, tc.TopicId }).IsUnique();
            e.HasIndex(tc => new { tc.UserId, tc.Stage });
            e.Ignore(tc => tc.EffectiveStage);
            e.Ignore(tc => tc.IsVerifiedMastered);
            e.HasOne(tc => tc.User).WithMany(u => u.TopicCompetencies).HasForeignKey(tc => tc.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(tc => tc.Topic).WithMany(t => t.Competencies).HasForeignKey(tc => tc.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Assessment>(e =>
        {
            e.Property(a => a.Title).HasMaxLength(220).IsRequired();
            e.HasOne(a => a.Course).WithMany(c => c.Assessments).HasForeignKey(a => a.CourseId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.Topic).WithMany(t => t.Assessments).HasForeignKey(a => a.TopicId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Question>(e =>
        {
            e.HasOne(q => q.Assessment).WithMany(a => a.Questions).HasForeignKey(q => q.AssessmentId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(q => q.Topic).WithMany(t => t.Questions).HasForeignKey(q => q.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<QuestionOption>(e =>
        {
            e.HasOne(o => o.Question).WithMany(q => q.Options).HasForeignKey(o => o.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AssessmentAttempt>(e =>
        {
            e.HasIndex(a => new { a.UserId, a.AssessmentId, a.StartedAtUtc });
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Assessment).WithMany(ass => ass.Attempts).HasForeignKey(a => a.AssessmentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttemptAnswer>(e =>
        {
            e.HasIndex(aa => new { aa.AttemptId, aa.QuestionId }).IsUnique();
            e.HasOne(aa => aa.Attempt).WithMany(a => a.Answers).HasForeignKey(aa => aa.AttemptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(aa => aa.Question).WithMany().HasForeignKey(aa => aa.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CodingExercise>(e =>
        {
            e.Property(ce => ce.Title).HasMaxLength(220).IsRequired();
            e.HasOne(ce => ce.Topic).WithMany(t => t.CodingExercises).HasForeignKey(ce => ce.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExerciseSubmission>(e =>
        {
            e.HasIndex(es => new { es.UserId, es.CodingExerciseId });
            e.HasOne(es => es.User).WithMany().HasForeignKey(es => es.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(es => es.CodingExercise).WithMany(ce => ce.Submissions).HasForeignKey(es => es.CodingExerciseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DebuggingRecord>(e =>
        {
            e.Property(d => d.Title).HasMaxLength(220).IsRequired();
            e.HasIndex(d => new { d.UserId, d.Language, d.ErrorCategory });
            e.HasOne(d => d.User).WithMany(u => u.DebuggingRecords).HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(d => d.Topic).WithMany().HasForeignKey(d => d.TopicId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<StudySession>(e =>
        {
            e.HasIndex(s => new { s.UserId, s.StartedAtUtc });
            e.HasOne(s => s.User).WithMany(u => u.StudySessions).HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Course).WithMany().HasForeignKey(s => s.CourseId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(s => s.Topic).WithMany().HasForeignKey(s => s.TopicId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<RevisionSchedule>(e =>
        {
            e.HasIndex(r => new { r.UserId, r.TopicId }).IsUnique();
            e.HasIndex(r => new { r.UserId, r.NextDueAtUtc });
            e.HasOne(r => r.User).WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Topic).WithMany().HasForeignKey(r => r.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RevisionLog>(e =>
        {
            e.HasIndex(rl => new { rl.UserId, rl.ReviewedAtUtc });
            e.HasOne(rl => rl.RevisionSchedule).WithMany(rs => rs.Logs).HasForeignKey(rl => rl.RevisionScheduleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(rl => rl.User).WithMany().HasForeignKey(rl => rl.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(rl => rl.Topic).WithMany().HasForeignKey(rl => rl.TopicId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Project>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(200).IsRequired();
            e.HasOne(p => p.User).WithMany(u => u.Projects).HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProjectMilestone>(e =>
        {
            e.Property(m => m.Title).HasMaxLength(200).IsRequired();
            e.HasOne(m => m.Project).WithMany(p => p.Milestones).HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProjectTask>(e =>
        {
            e.Property(t => t.Title).HasMaxLength(250).IsRequired();
            e.HasOne(t => t.Project).WithMany(p => p.Tasks).HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(t => t.Milestone).WithMany(m => m.Tasks).HasForeignKey(t => t.MilestoneId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ProjectSkillLink>(e =>
        {
            e.HasOne(s => s.Project).WithMany(p => p.SkillLinks).HasForeignKey(s => s.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Course).WithMany().HasForeignKey(s => s.CourseId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(s => s.Module).WithMany().HasForeignKey(s => s.ModuleId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(s => s.Topic).WithMany().HasForeignKey(s => s.TopicId).OnDelete(DeleteBehavior.SetNull);
        });
    }
}
