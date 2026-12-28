using System.Text.Json;
using DevPath.Core.Domain;
using DevPath.Core.Entities;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Infrastructure.Services;

public class CurriculumSeedService(DevPathDbContext db)
{
    private static readonly (string PathFile, string TopicGlob, bool AutoEnrolFirstCourse)[] OfficialPacks =
    [
        ("learning-path-csharp-backend.json", "stage-*.json", true),
        ("learning-path-fullstack-flexible.json", "fullstack-*.json", false)
    ];

    public async Task SeedStarterCurriculumForUserAsync(Guid userId, string contentSeedDirectory, CancellationToken ct = default)
    {
        if (await db.LearningPaths.AnyAsync(p => p.UserId == userId, ct))
            return;

        foreach (var (pathFile, topicGlob, autoEnrol) in OfficialPacks)
        {
            await SeedPathPackForUserAsync(userId, contentSeedDirectory, pathFile, topicGlob, autoEnrol, ct);
        }
    }

    public record StarterSyncResult(int AddedTopics, int AddedQuestions);

    /// <summary>
    /// Safely adds any new official learning paths (e.g., Fullstack Flexible Stack Track), populates genuinely empty
    /// seeded modules, and additively imports any newly authored quiz/diagnostic questions into existing assessments
    /// without modifying, duplicating, or deleting any user progress, custom lessons, or completed attempts.
    /// </summary>
    public async Task<StarterSyncResult> SyncMissingStarterTopicsForUserAsync(Guid userId, string contentSeedDirectory, CancellationToken ct = default)
    {
        int totalAddedTopics = 0;
        int totalAddedQuestions = 0;

        foreach (var (pathFileName, topicGlob, autoEnrol) in OfficialPacks)
        {
            var result = await SyncSinglePackForUserAsync(userId, contentSeedDirectory, pathFileName, topicGlob, autoEnrol, ct);
            totalAddedTopics += result.AddedTopics;
            totalAddedQuestions += result.AddedQuestions;
        }

        return new StarterSyncResult(totalAddedTopics, totalAddedQuestions);
    }

    private async Task<StarterSyncResult> SyncSinglePackForUserAsync(
        Guid userId, string contentSeedDirectory, string pathFileName, string topicGlob, bool autoEnrol, CancellationToken ct)
    {
        var pathFile = Path.Combine(contentSeedDirectory, pathFileName);
        if (!File.Exists(pathFile)) return new StarterSyncResult(0, 0);

        var pack = JsonSerializer.Deserialize<SeedLearningPathPack>(
            await File.ReadAllTextAsync(pathFile, ct), JsonHelpers.DefaultOptions);
        if (pack is null) return new StarterSyncResult(0, 0);

        var existingPath = await db.LearningPaths
            .Include(p => p.PathCourses)
                .ThenInclude(pc => pc.Course)
                    .ThenInclude(c => c.Modules)
                        .ThenInclude(m => m.Topics)
                            .ThenInclude(t => t.Assessments)
                                .ThenInclude(a => a.Questions)
            .Include(p => p.PathCourses)
                .ThenInclude(pc => pc.Course)
                    .ThenInclude(c => c.Modules)
                        .ThenInclude(m => m.Topics)
                            .ThenInclude(t => t.Lessons)
                                .ThenInclude(l => l.Sections)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.Title == pack.LearningPath.Title, ct);

        if (existingPath is null)
        {
            var seeded = await SeedPathPackForUserAsync(userId, contentSeedDirectory, pathFileName, topicGlob, autoEnrol, ct);
            return new StarterSyncResult(seeded.AddedTopics, seeded.AddedQuestions);
        }

        // Match each official pack course to the user's existing course (by Title or Path SortOrder),
        // and additively create any newly added official modules without touching user progress or custom lessons.
        var moduleByKey = new Dictionary<string, Module>(StringComparer.OrdinalIgnoreCase);
        int addedModules = 0;

        foreach (var c in pack.Courses)
        {
            var existingCourse = existingPath.PathCourses
                .Select(pc => pc.Course)
                .FirstOrDefault(ec => string.Equals(ec.Title, c.Title, StringComparison.OrdinalIgnoreCase))
                ?? existingPath.PathCourses
                    .FirstOrDefault(pc => pc.SortOrder == c.SortOrder)?.Course;

            if (existingCourse is null) continue;

            // Gently refresh official stack metadata when a pack course expands (preserving custom renames)
            var prefix = c.Title.Split(':')[0];
            if (existingCourse.Title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                existingCourse.Title = c.Title;
                existingCourse.Technology = c.Technology;
                existingCourse.Description = c.Description;
                existingCourse.EstimatedHours = c.EstimatedHours;
            }

            int nextSortOrder = existingCourse.Modules.Count == 0
                ? 1
                : existingCourse.Modules.Max(m => m.SortOrder) + 1;

            foreach (var m in c.Modules)
            {
                var existingMod = existingCourse.Modules.FirstOrDefault(em =>
                    string.Equals(em.Title, m.Title, StringComparison.OrdinalIgnoreCase));

                if (existingMod is null)
                {
                    var newModule = new Module
                    {
                        CourseId = existingCourse.Id,
                        Course = existingCourse,
                        Title = m.Title,
                        Description = m.Description,
                        Difficulty = ParseEnum(m.Difficulty, DifficultyLevel.Beginner),
                        EstimatedMinutes = m.EstimatedMinutes,
                        SortOrder = nextSortOrder++,
                        IsRequired = m.IsRequired
                    };
                    db.Modules.Add(newModule);
                    existingCourse.Modules.Add(newModule);
                    moduleByKey[m.Key] = newModule;
                    addedModules++;
                }
                else
                {
                    moduleByKey[m.Key] = existingMod;
                }
            }
        }

        if (addedModules > 0)
        {
            existingPath.EstimatedHours = pack.LearningPath.EstimatedHours;
            existingPath.Description = pack.LearningPath.Description;
            await db.SaveChangesAsync(ct);
        }

        var richFiles = Directory.Exists(contentSeedDirectory)
            ? Directory.GetFiles(contentSeedDirectory, topicGlob).OrderBy(f => f).ToList()
            : new List<string>();

        int addedTopics = 0;
        int addedQuestions = 0;
        int addedVisuals = 0;
        var resolvedTopicByKey = new Dictionary<string, Topic>(StringComparer.OrdinalIgnoreCase);
        var pendingPrereqs = new List<(string TopicKey, List<string> PrereqKeys)>();

        foreach (var file in richFiles)
        {
            var richPack = JsonSerializer.Deserialize<RichContentPack>(
                await File.ReadAllTextAsync(file, ct), JsonHelpers.DefaultOptions);
            if (richPack?.Topics is null) continue;

            foreach (var t in richPack.Topics)
            {
                if (!moduleByKey.TryGetValue(t.ModuleKey, out var targetModule)) continue;

                if (targetModule.Topics.Count == 0)
                {
                    var topic = AddRichTopicEntities(targetModule, t);
                    targetModule.Topics.Add(topic);
                    if (!string.IsNullOrWhiteSpace(t.Key)) resolvedTopicByKey[t.Key] = topic;
                    if (t.PrerequisiteTopicKeys is { Count: > 0 })
                        pendingPrereqs.Add((t.Key, t.PrerequisiteTopicKeys));
                    addedTopics++;
                    addedQuestions += t.Assessment?.Questions?.Count ?? 0;
                }
                else
                {
                    var existingTopic = targetModule.Topics.First();
                    if (!string.IsNullOrWhiteSpace(t.Key)) resolvedTopicByKey[t.Key] = existingTopic;

                    // Additively sync any newly added animated visual cartoons (visual:*) into existing official lessons
                    if (t.Lessons is { Count: > 0 } && existingTopic.Lessons.FirstOrDefault() is { } existingLesson)
                    {
                        var existingVisuals = existingLesson.Sections
                            .Where(s => !string.IsNullOrWhiteSpace(s.DiagramMermaid))
                            .Select(s => s.DiagramMermaid.Trim())
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);

                        int nextSecOrder = existingLesson.Sections.Count == 0
                            ? 1
                            : existingLesson.Sections.Max(s => s.SortOrder) + 1;

                        foreach (var seedSec in t.Lessons[0].Sections.Where(s =>
                            !string.IsNullOrWhiteSpace(s.DiagramMermaid) &&
                            s.DiagramMermaid.StartsWith("visual:", StringComparison.OrdinalIgnoreCase)))
                        {
                            var mermaid = seedSec.DiagramMermaid!.Trim();
                            if (existingVisuals.Contains(mermaid)) continue;
                            var newSec = new LessonSection
                            {
                                LessonId = existingLesson.Id,
                                Lesson = existingLesson,
                                SortOrder = nextSecOrder++,
                                SectionType = LessonSectionType.Diagram,
                                Title = seedSec.Title,
                                ContentMarkdown = seedSec.ContentMarkdown ?? string.Empty,
                                DiagramMermaid = mermaid
                            };
                            db.LessonSections.Add(newSec);
                            existingLesson.Sections.Add(newSec);
                            existingVisuals.Add(mermaid);
                            addedVisuals++;
                        }
                    }

                    // Additively sync any newly expanded quiz questions without modifying existing questions or attempts!
                    if (t.Assessment is not null && existingTopic.Assessments.FirstOrDefault() is { } existingAss)
                    {
                        var existingPrompts = existingAss.Questions
                            .Select(q => q.PromptMarkdown.Trim())
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);

                        foreach (var sq in t.Assessment.Questions)
                        {
                            if (existingPrompts.Contains(sq.PromptMarkdown.Trim())) continue;
                            AddSeedQuestionToAssessment(existingAss, existingTopic, sq);
                            existingPrompts.Add(sq.PromptMarkdown.Trim());
                            addedQuestions++;
                        }
                    }
                }
            }
        }

        if (addedTopics > 0)
        {
            await db.SaveChangesAsync(ct);
            foreach (var (topicKey, prereqKeys) in pendingPrereqs)
            {
                if (!resolvedTopicByKey.TryGetValue(topicKey, out var topic)) continue;
                foreach (var pk in prereqKeys)
                {
                    if (!resolvedTopicByKey.TryGetValue(pk, out var prereq) || prereq.Id == topic.Id) continue;
                    db.TopicPrerequisites.Add(new TopicPrerequisite
                    {
                        TopicId = topic.Id,
                        PrerequisiteTopicId = prereq.Id
                    });
                }
            }
        }

        // Additively sync newly expanded Placement Diagnostic questions
        if (pack.PlacementDiagnostic is not null)
        {
            var existingDiag = await db.Assessments
                .Include(a => a.Questions)
                .Include(a => a.Course)
                .FirstOrDefaultAsync(a => a.IsDiagnosticPlacement && a.Course != null && a.Course.UserId == userId, ct);

            if (existingDiag is not null)
            {
                existingDiag.Title = pack.PlacementDiagnostic.Title;
                existingDiag.Description = pack.PlacementDiagnostic.Description;
                existingDiag.TimeLimitMinutes = pack.PlacementDiagnostic.TimeLimitMinutes;

                var existingDiagPrompts = existingDiag.Questions
                    .Select(q => q.PromptMarkdown.Trim())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var dq in pack.PlacementDiagnostic.Questions)
                {
                    if (existingDiagPrompts.Contains(dq.PromptMarkdown.Trim())) continue;
                    if (string.IsNullOrWhiteSpace(dq.TopicKey) || !resolvedTopicByKey.TryGetValue(dq.TopicKey, out var linkedTopic))
                        continue;

                    AddSeedQuestionToAssessment(existingDiag, linkedTopic, dq, forceAutoGraded: true);
                    existingDiagPrompts.Add(dq.PromptMarkdown.Trim());
                    addedQuestions++;
                }
            }
        }

        if (addedTopics > 0 || addedQuestions > 0 || addedVisuals > 0)
            await db.SaveChangesAsync(ct);

        return new StarterSyncResult(addedTopics, addedQuestions);
    }

    private void AddSeedQuestionToAssessment(Assessment assessment, Topic topic, SeedQuestion q, bool forceAutoGraded = false)
    {
        var qType = ParseEnum(q.QuestionType, QuestionType.MultipleChoice);
        var isManual = !forceAutoGraded && (q.RequiresManualGrading ?? (q.Options.Count == 0 && qType is
            QuestionType.PracticalCodingChallenge or
            QuestionType.WrittenExplanation or
            QuestionType.ScenarioBased or
            QuestionType.DebuggingExercise or
            QuestionType.CodeCorrection));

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

    private async Task<StarterSyncResult> SeedPathPackForUserAsync(
        Guid userId, string contentSeedDirectory, string pathFileName, string topicGlob, bool autoEnrolFirstCourse, CancellationToken ct)
    {
        var pathFile = Path.Combine(contentSeedDirectory, pathFileName);
        if (!File.Exists(pathFile))
            return new StarterSyncResult(0, 0);

        var json = await File.ReadAllTextAsync(pathFile, ct);
        var pack = JsonSerializer.Deserialize<SeedLearningPathPack>(json, JsonHelpers.DefaultOptions);
        if (pack is null) return new StarterSyncResult(0, 0);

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

        // 3. Create editable Learning Path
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

        // 4. Create Stage Courses & Modules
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
                Status = (autoEnrolFirstCourse && c.SortOrder == 1) ? CourseStatus.Active : CourseStatus.NotStarted,
                StartDateUtc = (autoEnrolFirstCourse && c.SortOrder == 1) ? DateTime.UtcNow : null
            };
            db.Courses.Add(course);
            courseByKey[c.Key] = course;

            if (autoEnrolFirstCourse && c.SortOrder == 1)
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

        // 5. Link Courses into Learning Path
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

        // 6. Load all matching topic teaching packs
        var richFiles = Directory.Exists(contentSeedDirectory)
            ? Directory.GetFiles(contentSeedDirectory, topicGlob).OrderBy(f => f).ToList()
            : new List<string>();

        var topicByKey = new Dictionary<string, Topic>(StringComparer.OrdinalIgnoreCase);
        var pendingPrereqs = new List<(string TopicKey, List<string> PrereqKeys)>();
        int addedTopics = 0;
        int addedQuestions = 0;

        foreach (var file in richFiles)
        {
            var richJson = await File.ReadAllTextAsync(file, ct);
            var richPack = JsonSerializer.Deserialize<RichContentPack>(richJson, JsonHelpers.DefaultOptions);
            if (richPack?.Topics is null) continue;

            foreach (var t in richPack.Topics)
            {
                if (!moduleByKey.TryGetValue(t.ModuleKey, out var module)) continue;

                var topic = AddRichTopicEntities(module, t);
                topicByKey[t.Key] = topic;
                addedTopics++;
                addedQuestions += t.Assessment?.Questions?.Count ?? 0;

                if (t.PrerequisiteTopicKeys is { Count: > 0 })
                    pendingPrereqs.Add((t.Key, t.PrerequisiteTopicKeys));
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

        // 8. Seed cross-stage Placement Diagnostic Assessment (if configured)
        if (pack.PlacementDiagnostic is not null && courseByKey.Values.FirstOrDefault() is { } firstCourse)
        {
            var diag = new Assessment
            {
                CourseId = firstCourse.Id,
                TopicId = null,
                Title = pack.PlacementDiagnostic.Title,
                Description = pack.PlacementDiagnostic.Description,
                PassingScorePercent = pack.PlacementDiagnostic.PassingScorePercent,
                TimeLimitMinutes = pack.PlacementDiagnostic.TimeLimitMinutes,
                RandomizeQuestions = false,
                IsDiagnosticPlacement = true
            };
            db.Assessments.Add(diag);

            foreach (var q in pack.PlacementDiagnostic.Questions)
            {
                if (string.IsNullOrWhiteSpace(q.TopicKey) || !topicByKey.TryGetValue(q.TopicKey, out var linkedTopic))
                    continue;

                var question = new Question
                {
                    Assessment = diag,
                    TopicId = linkedTopic.Id,
                    QuestionType = ParseEnum(q.QuestionType, QuestionType.MultipleChoice),
                    PromptMarkdown = q.PromptMarkdown,
                    CodeSnippet = q.CodeSnippet ?? string.Empty,
                    CodeLanguage = string.IsNullOrWhiteSpace(q.CodeLanguage) ? "csharp" : q.CodeLanguage,
                    ReferenceAnswer = q.ReferenceAnswer ?? string.Empty,
                    ExplanationMarkdown = q.ExplanationMarkdown ?? string.Empty,
                    Difficulty = ParseEnum(q.Difficulty, DifficultyLevel.Beginner),
                    Points = q.Points > 0 ? q.Points : 1.0,
                    RequiresManualGrading = false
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

        // 9. Recompute course & path realistic hours from actual topic workloads
        foreach (var course in courseByKey.Values)
        {
            var topicMins = topicByKey.Values
                .Where(t => moduleByKey.Values.Any(m => m.Id == t.ModuleId && m.CourseId == course.Id))
                .Sum(t => t.EstimatedMinutes);
            if (topicMins > 0)
                course.EstimatedHours = Math.Round(topicMins / 60.0, 1);
        }
        learningPath.EstimatedHours = Math.Round(courseByKey.Values.Sum(c => c.EstimatedHours), 1);

        await db.SaveChangesAsync(ct);
        return new StarterSyncResult(addedTopics, addedQuestions + (pack.PlacementDiagnostic?.Questions?.Count ?? 0));
    }

    private Topic AddRichTopicEntities(Module module, SeedRichTopic t)
    {
        var topic = new Topic
        {
            ModuleId = module.Id,
            Title = t.Title,
            Description = t.Description,
            LearningObjectivesJson = JsonHelpers.Serialize(t.LearningObjectives),
            Difficulty = ParseEnum(t.Difficulty, DifficultyLevel.Beginner),
            Tier = ParseEnum(t.Tier, TopicTier.Essential),
            EstimatedMinutes = t.EstimatedMinutes,
            SortOrder = t.SortOrder,
            IsRequired = t.IsRequired,
            RevisionSummaryMarkdown = t.RevisionSummaryMarkdown
        };
        db.Topics.Add(topic);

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
                AddSeedQuestionToAssessment(assessment, topic, q);
            }
        }

        return topic;
    }

    private static TEnum ParseEnum<TEnum>(string? value, TEnum fallback) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, true, out var parsed) ? parsed : fallback;

    private sealed class SeedLearningPathPack
    {
        public List<SeedCategory> Categories { get; set; } = new();
        public List<SeedTechnology> Technologies { get; set; } = new();
        public SeedPath LearningPath { get; set; } = new();
        public List<SeedCourse> Courses { get; set; } = new();
        public SeedDiagnostic? PlacementDiagnostic { get; set; }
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
    private sealed class SeedModule { public string Key { get; set; } = ""; public string Title { get; set; } = ""; public string Difficulty { get; set; } = "Beginner"; public int EstimatedMinutes { get; set; } = 30; public bool IsRequired { get; set; } = true; public string Description { get; set; } = ""; }

    private sealed class SeedDiagnostic
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public double PassingScorePercent { get; set; } = 70;
        public int? TimeLimitMinutes { get; set; } = 15;
        public List<SeedDiagnosticQuestion> Questions { get; set; } = new();
    }
    private sealed class SeedDiagnosticQuestion : SeedQuestion { public string TopicKey { get; set; } = ""; }

    private sealed class RichContentPack { public List<SeedRichTopic> Topics { get; set; } = new(); }
    private sealed class SeedRichTopic
    {
        public string Key { get; set; } = "";
        public string ModuleKey { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public List<string> LearningObjectives { get; set; } = new();
        public string Difficulty { get; set; } = "Beginner";
        public string Tier { get; set; } = "Essential";
        public int EstimatedMinutes { get; set; } = 35;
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
    private class SeedQuestion { public string QuestionType { get; set; } = "MultipleChoice"; public string PromptMarkdown { get; set; } = ""; public string? CodeSnippet { get; set; } public string? CodeLanguage { get; set; } public string? ReferenceAnswer { get; set; } public string? ExplanationMarkdown { get; set; } public string Difficulty { get; set; } = "Beginner"; public double Points { get; set; } = 1; public bool? RequiresManualGrading { get; set; } public List<SeedOption> Options { get; set; } = new(); }
    private sealed class SeedOption { public string Label { get; set; } = ""; public bool IsCorrect { get; set; } }
}
