using System.Text.Json;
using DevPath.Core.Domain;
using DevPath.Core.Entities;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Infrastructure.Services;

public class CurriculumSeedService(DevPathDbContext db)
{
    public async Task SeedStarterCurriculumForUserAsync(Guid userId, string contentSeedDirectory, CancellationToken ct = default)
    {
        if (await db.LearningPaths.AnyAsync(p => p.UserId == userId, ct))
            return;

        var pathFile = Path.Combine(contentSeedDirectory, "learning-path-csharp-backend.json");
        if (!File.Exists(pathFile))
            return;

        var json = await File.ReadAllTextAsync(pathFile, ct);
        var pack = JsonSerializer.Deserialize<SeedLearningPathPack>(json, JsonHelpers.DefaultOptions);
        if (pack is null) return;

        // 1. Ensure shared taxonomy categories
        var existingCats = await db.Categories.ToDictionaryAsync(c => c.Slug, ct);
        foreach (var cat in pack.Categories)
        {
            if (!existingCats.ContainsKey(cat.Slug))
            {
                var entity = new Category { Name = cat.Name, Slug = cat.Slug, Description = cat.Description };
                db.Categories.Add(entity);
                existingCats[cat.Slug] = entity;
            }
        }

        // 2. Ensure shared technologies
        var existingTechs = (await db.Technologies.Select(t => new { t.Name, t.Kind }).ToListAsync(ct))
            .Select(t => (t.Name, t.Kind))
            .ToHashSet();
        foreach (var tech in pack.Technologies)
        {
            var kind = Enum.TryParse<TechnologyKind>(tech.Kind, true, out var k) ? k : TechnologyKind.Language;
            var key = (tech.Name, kind);
            if (!existingTechs.Contains(key))
            {
                db.Technologies.Add(new Technology { Name = tech.Name, Kind = kind, Description = tech.Description });
                existingTechs.Add(key);
            }
        }
        await db.SaveChangesAsync(ct);

        // 3. Create editable Learning Path for this user
        var learningPath = new LearningPath
        {
            UserId = userId,
            Title = pack.LearningPath.Title,
            Description = pack.LearningPath.Description,
            TargetDiscipline = pack.LearningPath.TargetDiscipline,
            EstimatedHours = pack.LearningPath.EstimatedHours,
            CompletionCriteria = pack.LearningPath.CompletionCriteria
        };
        db.LearningPaths.Add(learningPath);

        // 4. Create all 8 Courses & 125 Modules from JSON
        var courseByKey = new Dictionary<string, Course>(StringComparer.OrdinalIgnoreCase);
        var moduleByKey = new Dictionary<string, Module>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in pack.Courses)
        {
            existingCats.TryGetValue(c.CategorySlug, out var cat);
            var course = new Course
            {
                UserId = userId,
                CategoryId = cat?.Id,
                Title = c.Title,
                Description = c.Description,
                Technology = c.Technology,
                Difficulty = ParseEnum(c.Difficulty, DifficultyLevel.Beginner),
                LearningObjectivesJson = JsonHelpers.Serialize(c.LearningObjectives),
                Prerequisites = c.Prerequisites,
                EstimatedHours = c.EstimatedHours,
                Status = c.SortOrder == 1 ? CourseStatus.Active : CourseStatus.NotStarted,
                StartDateUtc = c.SortOrder == 1 ? DateTime.UtcNow : null
            };
            db.Courses.Add(course);
            courseByKey[c.Key] = course;

            if (c.SortOrder == 1)
            {
                db.CourseEnrolments.Add(new CourseEnrolment
                {
                    UserId = userId,
                    Course = course,
                    Status = CourseStatus.Active,
                    EnrolledAtUtc = DateTime.UtcNow
                });
            }

            int modOrder = 1;
            foreach (var m in c.Modules)
            {
                var module = new Module
                {
                    Course = course,
                    Title = m.Title,
                    Description = m.Description,
                    Difficulty = ParseEnum(m.Difficulty, DifficultyLevel.Beginner),
                    EstimatedMinutes = m.EstimatedMinutes,
                    SortOrder = modOrder++,
                    IsRequired = m.IsRequired
                };
                db.Modules.Add(module);
                moduleByKey[m.Key] = module;
            }
        }

        await db.SaveChangesAsync(ct);

        // 5. Link Courses into the Learning Path with prerequisites and ordering
        foreach (var c in pack.Courses)
        {
            var course = courseByKey[c.Key];
            Guid? prereqId = null;
            if (!string.IsNullOrWhiteSpace(c.PrerequisiteCourseKey) &&
                courseByKey.TryGetValue(c.PrerequisiteCourseKey, out var prereqCourse))
            {
                prereqId = prereqCourse.Id;
            }

            db.LearningPathCourses.Add(new LearningPathCourse
            {
                LearningPathId = learningPath.Id,
                CourseId = course.Id,
                SortOrder = c.SortOrder,
                IsRequired = c.IsRequiredInPath,
                PrerequisiteCourseId = prereqId
            });
        }
        await db.SaveChangesAsync(ct);

        // 6. Load all rich educational content packs (rich-lessons-*.json)
        var richFiles = Directory.Exists(contentSeedDirectory)
            ? Directory.GetFiles(contentSeedDirectory, "rich-lessons-*.json").OrderBy(f => f).ToList()
            : new List<string>();

        var topicByKey = new Dictionary<string, Topic>(StringComparer.OrdinalIgnoreCase);
        var pendingPrereqs = new List<(string TopicKey, List<string> PrereqKeys)>();

        foreach (var file in richFiles)
        {
            var richJson = await File.ReadAllTextAsync(file, ct);
            var richPack = JsonSerializer.Deserialize<RichContentPack>(richJson, JsonHelpers.DefaultOptions);
            if (richPack?.Topics is null) continue;

            foreach (var t in richPack.Topics)
            {
                if (!moduleByKey.TryGetValue(t.ModuleKey, out var module)) continue;

                var topic = new Topic
                {
                    ModuleId = module.Id,
                    Title = t.Title,
                    Description = t.Description,
                    LearningObjectivesJson = JsonHelpers.Serialize(t.LearningObjectives),
                    Difficulty = ParseEnum(t.Difficulty, DifficultyLevel.Beginner),
                    EstimatedMinutes = t.EstimatedMinutes,
                    SortOrder = t.SortOrder,
                    IsRequired = t.IsRequired,
                    RevisionSummaryMarkdown = t.RevisionSummaryMarkdown
                };
                db.Topics.Add(topic);
                topicByKey[t.Key] = topic;

                if (t.PrerequisiteTopicKeys is { Count: > 0 })
                    pendingPrereqs.Add((t.Key, t.PrerequisiteTopicKeys));

                int lessonOrder = 1;
                foreach (var l in t.Lessons)
                {
                    var lesson = new Lesson
                    {
                        Topic = topic,
                        Title = l.Title,
                        LessonType = ParseEnum(l.LessonType, LessonType.ConceptualExplanation),
                        Summary = l.Summary,
                        SortOrder = lessonOrder++,
                        EstimatedMinutes = l.EstimatedMinutes,
                        ExternalUrl = l.ExternalUrl ?? string.Empty
                    };
                    db.Lessons.Add(lesson);

                    int secOrder = 1;
                    foreach (var s in l.Sections)
                    {
                        db.LessonSections.Add(new LessonSection
                        {
                            Lesson = lesson,
                            SortOrder = secOrder++,
                            SectionType = ParseEnum(s.SectionType, LessonSectionType.Explanation),
                            Title = s.Title,
                            ContentMarkdown = s.ContentMarkdown ?? string.Empty,
                            CodeSnippet = s.CodeSnippet ?? string.Empty,
                            CodeLanguage = string.IsNullOrWhiteSpace(s.CodeLanguage) ? "csharp" : s.CodeLanguage,
                            ExpectedOutput = s.ExpectedOutput ?? string.Empty,
                            DiagramMermaid = s.DiagramMermaid ?? string.Empty,
                            InteractivePayloadJson = s.InteractivePayload is not null
                                ? JsonHelpers.Serialize(s.InteractivePayload)
                                : string.Empty
                        });
                    }
                }

                foreach (var r in t.Resources)
                {
                    db.LearningResources.Add(new LearningResource
                    {
                        Topic = topic,
                        Title = r.Title,
                        Provider = r.Provider,
                        Url = r.Url,
                        ResourceType = r.ResourceType,
                        RecommendationReason = r.RecommendationReason,
                        IsRequired = r.IsRequired
                    });
                }

                foreach (var ex in t.CodingExercises)
                {
                    db.CodingExercises.Add(new CodingExercise
                    {
                        Topic = topic,
                        Title = ex.Title,
                        Category = ParseEnum(ex.Category, CodingExerciseCategory.BuildFromScratch),
                        Difficulty = ParseEnum(ex.Difficulty, DifficultyLevel.Beginner),
                        InstructionsMarkdown = ex.InstructionsMarkdown,
                        StarterCode = ex.StarterCode ?? string.Empty,
                        CodeLanguage = string.IsNullOrWhiteSpace(ex.CodeLanguage) ? "csharp" : ex.CodeLanguage,
                        AcceptanceCriteriaJson = JsonHelpers.Serialize(ex.AcceptanceCriteria),
                        IsIndependentChallenge = ex.IsIndependentChallenge
                    });
                }

                if (t.Assessment is not null)
                {
                    var assessment = new Assessment
                    {
                        CourseId = module.CourseId,
                        Topic = topic,
                        Title = t.Assessment.Title,
                        Description = t.Assessment.Description,
                        PassingScorePercent = t.Assessment.PassingScorePercent,
                        TimeLimitMinutes = t.Assessment.TimeLimitMinutes,
                        QuestionCountToDraw = t.Assessment.QuestionCountToDraw,
                        RandomizeQuestions = t.Assessment.RandomizeQuestions
                    };
                    db.Assessments.Add(assessment);

                    foreach (var q in t.Assessment.Questions)
                    {
                        var qType = ParseEnum(q.QuestionType, QuestionType.MultipleChoice);
                        var isManual = q.RequiresManualGrading ?? qType is
                            QuestionType.PracticalCodingChallenge or
                            QuestionType.WrittenExplanation or
                            QuestionType.ScenarioBased or
                            QuestionType.DebuggingExercise or
                            QuestionType.CodeCorrection;

                        var question = new Question
                        {
                            Assessment = assessment,
                            Topic = topic,
                            QuestionType = qType,
                            PromptMarkdown = q.PromptMarkdown,
                            CodeSnippet = q.CodeSnippet ?? string.Empty,
                            CodeLanguage = string.IsNullOrWhiteSpace(q.CodeLanguage) ? "csharp" : q.CodeLanguage,
                            ReferenceAnswer = q.ReferenceAnswer ?? string.Empty,
                            ExplanationMarkdown = q.ExplanationMarkdown ?? string.Empty,
                            Difficulty = ParseEnum(q.Difficulty, DifficultyLevel.Beginner),
                            Points = q.Points > 0 ? q.Points : 1.0,
                            RequiresManualGrading = isManual
                        };
                        db.Questions.Add(question);

                        int optOrder = 1;
                        foreach (var opt in q.Options)
                        {
                            db.QuestionOptions.Add(new QuestionOption
                            {
                                Question = question,
                                Label = opt.Label,
                                IsCorrect = opt.IsCorrect,
                                SortOrder = optOrder++
                            });
                        }
                    }
                }
            }
        }

        await db.SaveChangesAsync(ct);

        // 7. Wire topic prerequisites
        foreach (var (topicKey, prereqKeys) in pendingPrereqs)
        {
            if (!topicByKey.TryGetValue(topicKey, out var topic)) continue;
            foreach (var pk in prereqKeys)
            {
                if (!topicByKey.TryGetValue(pk, out var prereq) || prereq.Id == topic.Id) continue;
                db.TopicPrerequisites.Add(new TopicPrerequisite
                {
                    TopicId = topic.Id,
                    PrerequisiteTopicId = prereq.Id
                });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Safely populates newly authored seed topics into empty matching modules for an existing user
    /// without modifying or duplicating any existing user topics, progress, or edits.
    /// </summary>
    public async Task<int> SyncMissingStarterTopicsForUserAsync(Guid userId, string contentSeedDirectory, CancellationToken ct = default)
    {
        var pathFile = Path.Combine(contentSeedDirectory, "learning-path-csharp-backend.json");
        if (!File.Exists(pathFile)) return 0;

        var pack = JsonSerializer.Deserialize<SeedLearningPathPack>(
            await File.ReadAllTextAsync(pathFile, ct), JsonHelpers.DefaultOptions);
        if (pack is null) return 0;

        // Map moduleKey -> (courseTitle, moduleTitle)
        var moduleKeyMeta = new Dictionary<string, (string CourseTitle, string ModuleTitle)>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in pack.Courses)
            foreach (var m in c.Modules)
                moduleKeyMeta[m.Key] = (c.Title, m.Title);

        var userModules = await db.Modules
            .Include(m => m.Course)
            .Include(m => m.Topics)
            .Where(m => m.Course.UserId == userId)
            .ToListAsync(ct);

        var richFiles = Directory.Exists(contentSeedDirectory)
            ? Directory.GetFiles(contentSeedDirectory, "rich-lessons-*.json").OrderBy(f => f).ToList()
            : new List<string>();

        int addedTopics = 0;
        foreach (var file in richFiles)
        {
            var richPack = JsonSerializer.Deserialize<RichContentPack>(
                await File.ReadAllTextAsync(file, ct), JsonHelpers.DefaultOptions);
            if (richPack?.Topics is null) continue;

            foreach (var t in richPack.Topics)
            {
                if (!moduleKeyMeta.TryGetValue(t.ModuleKey, out var meta)) continue;
                var targetModule = userModules.FirstOrDefault(m =>
                    string.Equals(m.Course.Title, meta.CourseTitle, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(m.Title, meta.ModuleTitle, StringComparison.OrdinalIgnoreCase));

                if (targetModule is null) continue;
                // Strictly populate ONLY empty modules so renamed/customized modules, existing progress,
                // custom lessons, and completed assessments can NEVER be duplicated or overwritten.
                if (targetModule.Topics.Count > 0)
                    continue;

                var topic = new Topic
                {
                    ModuleId = targetModule.Id,
                    Title = t.Title,
                    Description = t.Description,
                    LearningObjectivesJson = JsonHelpers.Serialize(t.LearningObjectives),
                    Difficulty = ParseEnum(t.Difficulty, DifficultyLevel.Beginner),
                    EstimatedMinutes = t.EstimatedMinutes,
                    SortOrder = t.SortOrder,
                    IsRequired = t.IsRequired,
                    RevisionSummaryMarkdown = t.RevisionSummaryMarkdown
                };
                db.Topics.Add(topic);
                targetModule.Topics.Add(topic);
                addedTopics++;

                int lessonOrder = 1;
                foreach (var l in t.Lessons)
                {
                    var lesson = new Lesson
                    {
                        Topic = topic,
                        Title = l.Title,
                        LessonType = ParseEnum(l.LessonType, LessonType.ConceptualExplanation),
                        Summary = l.Summary,
                        SortOrder = lessonOrder++,
                        EstimatedMinutes = l.EstimatedMinutes,
                        ExternalUrl = l.ExternalUrl ?? string.Empty
                    };
                    db.Lessons.Add(lesson);

                    int secOrder = 1;
                    foreach (var s in l.Sections)
                    {
                        db.LessonSections.Add(new LessonSection
                        {
                            Lesson = lesson,
                            SortOrder = secOrder++,
                            SectionType = ParseEnum(s.SectionType, LessonSectionType.Explanation),
                            Title = s.Title,
                            ContentMarkdown = s.ContentMarkdown ?? string.Empty,
                            CodeSnippet = s.CodeSnippet ?? string.Empty,
                            CodeLanguage = string.IsNullOrWhiteSpace(s.CodeLanguage) ? "csharp" : s.CodeLanguage,
                            ExpectedOutput = s.ExpectedOutput ?? string.Empty,
                            DiagramMermaid = s.DiagramMermaid ?? string.Empty,
                            InteractivePayloadJson = s.InteractivePayload is not null
                                ? JsonHelpers.Serialize(s.InteractivePayload)
                                : string.Empty
                        });
                    }
                }

                foreach (var r in t.Resources)
                {
                    db.LearningResources.Add(new LearningResource
                    {
                        Topic = topic,
                        Title = r.Title,
                        Provider = r.Provider,
                        Url = r.Url,
                        ResourceType = r.ResourceType,
                        RecommendationReason = r.RecommendationReason,
                        IsRequired = r.IsRequired
                    });
                }

                foreach (var ex in t.CodingExercises)
                {
                    db.CodingExercises.Add(new CodingExercise
                    {
                        Topic = topic,
                        Title = ex.Title,
                        Category = ParseEnum(ex.Category, CodingExerciseCategory.BuildFromScratch),
                        Difficulty = ParseEnum(ex.Difficulty, DifficultyLevel.Beginner),
                        InstructionsMarkdown = ex.InstructionsMarkdown,
                        StarterCode = ex.StarterCode ?? string.Empty,
                        CodeLanguage = string.IsNullOrWhiteSpace(ex.CodeLanguage) ? "csharp" : ex.CodeLanguage,
                        AcceptanceCriteriaJson = JsonHelpers.Serialize(ex.AcceptanceCriteria),
                        IsIndependentChallenge = ex.IsIndependentChallenge
                    });
                }

                if (t.Assessment is not null)
                {
                    var assessment = new Assessment
                    {
                        CourseId = targetModule.CourseId,
                        Topic = topic,
                        Title = t.Assessment.Title,
                        Description = t.Assessment.Description,
                        PassingScorePercent = t.Assessment.PassingScorePercent,
                        TimeLimitMinutes = t.Assessment.TimeLimitMinutes,
                        QuestionCountToDraw = t.Assessment.QuestionCountToDraw,
                        RandomizeQuestions = t.Assessment.RandomizeQuestions
                    };
                    db.Assessments.Add(assessment);

                    foreach (var q in t.Assessment.Questions)
                    {
                        var qType = ParseEnum(q.QuestionType, QuestionType.MultipleChoice);
                        var isManual = q.RequiresManualGrading ?? qType is
                            QuestionType.PracticalCodingChallenge or
                            QuestionType.WrittenExplanation or
                            QuestionType.ScenarioBased or
                            QuestionType.DebuggingExercise or
                            QuestionType.CodeCorrection;

                        var question = new Question
                        {
                            Assessment = assessment,
                            Topic = topic,
                            QuestionType = qType,
                            PromptMarkdown = q.PromptMarkdown,
                            CodeSnippet = q.CodeSnippet ?? string.Empty,
                            CodeLanguage = string.IsNullOrWhiteSpace(q.CodeLanguage) ? "csharp" : q.CodeLanguage,
                            ReferenceAnswer = q.ReferenceAnswer ?? string.Empty,
                            ExplanationMarkdown = q.ExplanationMarkdown ?? string.Empty,
                            Difficulty = ParseEnum(q.Difficulty, DifficultyLevel.Beginner),
                            Points = q.Points > 0 ? q.Points : 1.0,
                            RequiresManualGrading = isManual
                        };
                        db.Questions.Add(question);

                        int optOrder = 1;
                        foreach (var opt in q.Options)
                        {
                            db.QuestionOptions.Add(new QuestionOption
                            {
                                Question = question,
                                Label = opt.Label,
                                IsCorrect = opt.IsCorrect,
                                SortOrder = optOrder++
                            });
                        }
                    }
                }
            }
        }

        if (addedTopics > 0)
            await db.SaveChangesAsync(ct);

        return addedTopics;
    }

    private static TEnum ParseEnum<TEnum>(string? value, TEnum fallback) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, true, out var parsed) ? parsed : fallback;

    // Seed JSON schemas
    private sealed class SeedLearningPathPack
    {
        public List<SeedCategory> Categories { get; set; } = new();
        public List<SeedTechnology> Technologies { get; set; } = new();
        public SeedPath LearningPath { get; set; } = new();
        public List<SeedCourse> Courses { get; set; } = new();
    }
    private sealed class SeedCategory { public string Name { get; set; } = ""; public string Slug { get; set; } = ""; public string Description { get; set; } = ""; }
    private sealed class SeedTechnology { public string Name { get; set; } = ""; public string Kind { get; set; } = ""; public string Description { get; set; } = ""; }
    private sealed class SeedPath { public string Title { get; set; } = ""; public string Description { get; set; } = ""; public string TargetDiscipline { get; set; } = ""; public double EstimatedHours { get; set; } public string CompletionCriteria { get; set; } = ""; }
    private sealed class SeedCourse
    {
        public string Key { get; set; } = "";
        public string Title { get; set; } = "";
        public string CategorySlug { get; set; } = "";
        public string Technology { get; set; } = "";
        public string Difficulty { get; set; } = "Beginner";
        public double EstimatedHours { get; set; }
        public bool IsRequiredInPath { get; set; } = true;
        public int SortOrder { get; set; }
        public string? PrerequisiteCourseKey { get; set; }
        public string Prerequisites { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> LearningObjectives { get; set; } = new();
        public List<SeedModule> Modules { get; set; } = new();
    }
    private sealed class SeedModule { public string Key { get; set; } = ""; public string Title { get; set; } = ""; public string Difficulty { get; set; } = "Beginner"; public int EstimatedMinutes { get; set; } = 60; public bool IsRequired { get; set; } = true; public string Description { get; set; } = ""; }

    private sealed class RichContentPack { public List<SeedRichTopic> Topics { get; set; } = new(); }
    private sealed class SeedRichTopic
    {
        public string Key { get; set; } = "";
        public string ModuleKey { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> LearningObjectives { get; set; } = new();
        public string Difficulty { get; set; } = "Beginner";
        public int EstimatedMinutes { get; set; } = 45;
        public int SortOrder { get; set; } = 1;
        public bool IsRequired { get; set; } = true;
        public List<string> PrerequisiteTopicKeys { get; set; } = new();
        public string RevisionSummaryMarkdown { get; set; } = "";
        public List<SeedLesson> Lessons { get; set; } = new();
        public List<SeedResource> Resources { get; set; } = new();
        public List<SeedCodingExercise> CodingExercises { get; set; } = new();
        public SeedAssessment? Assessment { get; set; }
    }
    private sealed class SeedLesson { public string Title { get; set; } = ""; public string LessonType { get; set; } = "ConceptualExplanation"; public string Summary { get; set; } = ""; public int EstimatedMinutes { get; set; } = 20; public string? ExternalUrl { get; set; } public List<SeedLessonSection> Sections { get; set; } = new(); }
    private sealed class SeedLessonSection { public string SectionType { get; set; } = "Explanation"; public string Title { get; set; } = ""; public string? ContentMarkdown { get; set; } public string? CodeSnippet { get; set; } public string? CodeLanguage { get; set; } public string? ExpectedOutput { get; set; } public string? DiagramMermaid { get; set; } public object? InteractivePayload { get; set; } }
    private sealed class SeedResource { public string Title { get; set; } = ""; public string Provider { get; set; } = ""; public string Url { get; set; } = ""; public string ResourceType { get; set; } = "Documentation"; public string RecommendationReason { get; set; } = ""; public bool IsRequired { get; set; } }
    private sealed class SeedCodingExercise { public string Title { get; set; } = ""; public string Category { get; set; } = "BuildFromScratch"; public string Difficulty { get; set; } = "Beginner"; public string InstructionsMarkdown { get; set; } = ""; public string? StarterCode { get; set; } public string? CodeLanguage { get; set; } public List<string> AcceptanceCriteria { get; set; } = new(); public bool IsIndependentChallenge { get; set; } }
    private sealed class SeedAssessment { public string Title { get; set; } = ""; public string Description { get; set; } = ""; public double PassingScorePercent { get; set; } = 75; public int? TimeLimitMinutes { get; set; } public int? QuestionCountToDraw { get; set; } public bool RandomizeQuestions { get; set; } = true; public List<SeedQuestion> Questions { get; set; } = new(); }
    private sealed class SeedQuestion { public string QuestionType { get; set; } = "MultipleChoice"; public string PromptMarkdown { get; set; } = ""; public string? CodeSnippet { get; set; } public string? CodeLanguage { get; set; } public string? ReferenceAnswer { get; set; } public string? ExplanationMarkdown { get; set; } public string Difficulty { get; set; } = "Beginner"; public double Points { get; set; } = 1; public bool? RequiresManualGrading { get; set; } public List<SeedOption> Options { get; set; } = new(); }
    private sealed class SeedOption { public string Label { get; set; } = ""; public bool IsCorrect { get; set; } }
}
