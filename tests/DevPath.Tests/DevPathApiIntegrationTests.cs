using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
using DevPath.Core.Enums;

namespace DevPath.Tests;

public class DevPathApiIntegrationTests : IClassFixture<DevPathWebFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public DevPathApiIntegrationTests(DevPathWebFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<AuthResponse> RegisterAndAuthenticateAsync(string prefix)
    {
        var unique = $"{prefix}_{Guid.NewGuid():N}"[..18];
        var res = await _client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(
            $"{unique}@devpath.local", unique, "SecurePass123!", "Test Engineer"));
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts))!;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return auth;
    }

    [Fact]
    public async Task Register_SeedsEditableCSharpCurriculum_WithRealInteractiveLessons()
    {
        await RegisterAndAuthenticateAsync("seed");

        var paths = await _client.GetFromJsonAsync<List<LearningPathSummaryDto>>("/api/v1/learning-paths", JsonOpts);
        Assert.NotNull(paths);
        Assert.Single(paths);
        Assert.Equal("C# and .NET Backend Engineering", paths[0].Title);
        Assert.Equal(8, paths[0].TotalCourses);

        var courses = await _client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/v1/courses", JsonOpts);
        Assert.NotNull(courses);
        Assert.Equal(8, courses.Count);

        var csharpCourse = courses.First(c => c.Title == "C# Fundamentals");
        var detail = await _client.GetFromJsonAsync<CourseDetailDto>($"/api/v1/courses/{csharpCourse.Id}", JsonOpts);
        Assert.NotNull(detail);
        Assert.Equal(20, detail.Modules.Count);
        Assert.Contains(detail.Modules, m => !m.IsRequired); // Distinguishes core vs optional modules
        // All 20/20 modules in C# Fundamentals must have real authored topics (no empty modules)
        Assert.All(detail.Modules, m => Assert.NotEmpty(m.Topics));

        var firstTopic = detail.Modules.First().Topics.First();
        var topicDetail = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{firstTopic.Id}", JsonOpts);
        Assert.NotNull(topicDetail);
        Assert.NotEmpty(topicDetail.Lessons);
        Assert.True(topicDetail.Lessons[0].Sections.Count >= 5);
        Assert.NotEmpty(topicDetail.Resources);
        Assert.NotEmpty(topicDetail.CodingExercises);
        Assert.NotEmpty(topicDetail.Assessments);

        // Verify login works with the registered credentials
        var loginRes = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(
            $"{(await _client.GetFromJsonAsync<UserProfileDto>("/api/v1/auth/me", JsonOpts))!.Email}", "SecurePass123!"));
        loginRes.EnsureSuccessStatusCode();

        // Sync starter content must be idempotent when already seeded
        var syncRes = await _client.PostAsync("/api/v1/curriculum/sync-starter-content", null);
        syncRes.EnsureSuccessStatusCode();
        var syncBody = await syncRes.Content.ReadAsStringAsync();
        Assert.Contains("\"addedTopics\":0", syncBody);
    }

    [Fact]
    public async Task AssessmentAndLessonIntegrity_NeverLeaksAnswersBeforeSubmission_AndEvaluatesKnowledgeChecksServerSide()
    {
        await RegisterAndAuthenticateAsync("sec");

        var courses = await _client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/v1/courses", JsonOpts);
        var csharp = courses!.First(c => c.Title == "C# Fundamentals");
        var detail = await _client.GetFromJsonAsync<CourseDetailDto>($"/api/v1/courses/{csharp.Id}", JsonOpts);
        var firstTopic = detail!.Modules[0].Topics[0];

        // 1. Lesson API must strip correctIndex and explanation from KnowledgeCheck sections
        var topicDetail = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{firstTopic.Id}", JsonOpts);
        var kcSection = topicDetail!.Lessons.SelectMany(l => l.Sections).First(s => s.SectionType == LessonSectionType.KnowledgeCheck);
        Assert.DoesNotContain("correctIndex", kcSection.InteractivePayloadJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("explanation", kcSection.InteractivePayloadJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("prompt", kcSection.InteractivePayloadJson, StringComparison.OrdinalIgnoreCase);

        // 2. Backend evaluates knowledge check and returns feedback only upon POST /check
        var wrongCheckRes = await _client.PostAsJsonAsync($"/api/v1/lesson-sections/{kcSection.Id}/check", new CheckKnowledgeRequest(0));
        wrongCheckRes.EnsureSuccessStatusCode();
        var wrongCheck = (await wrongCheckRes.Content.ReadFromJsonAsync<KnowledgeCheckResultDto>(JsonOpts))!;
        Assert.False(wrongCheck.IsCorrect);
        Assert.False(string.IsNullOrWhiteSpace(wrongCheck.Explanation));

        var rightCheckRes = await _client.PostAsJsonAsync($"/api/v1/lesson-sections/{kcSection.Id}/check", new CheckKnowledgeRequest(wrongCheck.CorrectIndex));
        rightCheckRes.EnsureSuccessStatusCode();
        var rightCheck = (await rightCheckRes.Content.ReadFromJsonAsync<KnowledgeCheckResultDto>(JsonOpts))!;
        Assert.True(rightCheck.IsCorrect);

        // 3. Learner GET /assessments/{id}/questions must NOT expose keys even if ?includeKey=true is supplied
        var assId = topicDetail.Assessments[0].Id;
        var qWithParam = await _client.GetFromJsonAsync<List<QuestionDto>>($"/api/v1/assessments/{assId}/questions?includeKey=true", JsonOpts);
        Assert.NotNull(qWithParam);
        Assert.NotEmpty(qWithParam);
        Assert.All(qWithParam, q =>
        {
            Assert.Null(q.ReferenceAnswer);
            Assert.Null(q.ExplanationMarkdown);
            Assert.All(q.Options, o => Assert.Null(o.IsCorrect));
        });

        // 4. Starting an attempt must NOT leak keys, and GET /attempts/{id} before submit must return 400
        var active = await (await _client.PostAsync($"/api/v1/assessments/{assId}/attempts", null))
            .Content.ReadFromJsonAsync<ActiveAttemptDto>(JsonOpts);
        Assert.All(active!.Questions, q => Assert.All(q.Options, o => Assert.Null(o.IsCorrect)));
        var preSubmitGet = await _client.GetAsync($"/api/v1/attempts/{active.AttemptId}");
        Assert.Equal(HttpStatusCode.BadRequest, preSubmitGet.StatusCode);

        // 5. Revisions quickReviewQuestions must NOT leak answer keys
        (await _client.PostAsync($"/api/v1/revisions/topic/{firstTopic.Id}/schedule?dueNow=true", null)).EnsureSuccessStatusCode();
        var revisions = await _client.GetFromJsonAsync<List<RevisionItemDto>>("/api/v1/revisions", JsonOpts);
        var rev = revisions!.First(r => r.TopicId == firstTopic.Id);
        Assert.NotEmpty(rev.QuickReviewQuestions);
        Assert.All(rev.QuickReviewQuestions, q =>
        {
            Assert.Null(q.ReferenceAnswer);
            Assert.Null(q.ExplanationMarkdown);
            Assert.All(q.Options, o => Assert.Null(o.IsCorrect));
        });
    }

    [Fact]
    public async Task Extensibility_CreateCustomPythonCourse_AndReuseAcrossMultipleLearningPaths()
    {
        await RegisterAndAuthenticateAsync("ext");

        // Create a brand new non-C# course dynamically without touching code
        var createCourseRes = await _client.PostAsJsonAsync("/api/v1/courses", new CreateCourseRequest(
            "Python Backend with FastAPI", "Build async Python APIs", null, DifficultyLevel.Intermediate,
            "Python", ["Design async endpoints", "Model schemas with Pydantic"], "Basic Python", 24, "", null));
        Assert.Equal(HttpStatusCode.Created, createCourseRes.StatusCode);
        var pyCourse = (await createCourseRes.Content.ReadFromJsonAsync<CourseDetailDto>(JsonOpts))!;

        // Add custom module, topic, lesson, and section
        var modRes = await _client.PostAsJsonAsync("/api/v1/modules", new CreateModuleRequest(
            pyCourse.Id, "Async IO & FastAPI Routing", "Event loop basics", ["Understand async def"],
            DifficultyLevel.Intermediate, 60, 1, true));
        modRes.EnsureSuccessStatusCode();
        var mod = (await modRes.Content.ReadFromJsonAsync<ModuleSummaryDto>(JsonOpts))!;

        var topicRes = await _client.PostAsJsonAsync("/api/v1/topics", new CreateTopicRequest(
            mod.Id, "Path & Query Validation", "Type-safe request parsing", ["Use Pydantic"],
            DifficultyLevel.Intermediate, 45, 1, true));
        topicRes.EnsureSuccessStatusCode();
        var topic = (await topicRes.Content.ReadFromJsonAsync<TopicDetailDto>(JsonOpts))!;

        var lessonRes = await _client.PostAsJsonAsync("/api/v1/lessons", new CreateLessonRequest(
            topic.Id, "FastAPI Dependency Injection", LessonType.ConceptualExplanation, "How Depends works", 1, 20, null));
        lessonRes.EnsureSuccessStatusCode();
        var lesson = (await lessonRes.Content.ReadFromJsonAsync<LessonDto>(JsonOpts))!;

        var secRes = await _client.PostAsJsonAsync("/api/v1/lesson-sections", new UpsertLessonSectionRequest(
            lesson.Id, 1, LessonSectionType.CodeExample, "Minimal Endpoint", "Declare typed params",
            "from fastapi import FastAPI\napp = FastAPI()", "python", "200 OK", null, null));
        secRes.EnsureSuccessStatusCode();

        // Create TWO new learning paths and reuse the exact same Python course in both
        var p1Res = await _client.PostAsJsonAsync("/api/v1/learning-paths", new CreateLearningPathRequest(
            "Python Engineering", "Python track", "Backend", 100, "Complete all required"));
        var p2Res = await _client.PostAsJsonAsync("/api/v1/learning-paths", new CreateLearningPathRequest(
            "AI Engineering", "Applied AI track", "AI/ML", 140, "Complete all required"));
        var p1 = (await p1Res.Content.ReadFromJsonAsync<LearningPathDetailDto>(JsonOpts))!;
        var p2 = (await p2Res.Content.ReadFromJsonAsync<LearningPathDetailDto>(JsonOpts))!;

        (await _client.PostAsJsonAsync($"/api/v1/learning-paths/{p1.Id}/courses", new AttachCourseToPathRequest(pyCourse.Id, 1, true))).EnsureSuccessStatusCode();
        (await _client.PostAsJsonAsync($"/api/v1/learning-paths/{p2.Id}/courses", new AttachCourseToPathRequest(pyCourse.Id, 1, false))).EnsureSuccessStatusCode();

        var p1Loaded = await _client.GetFromJsonAsync<LearningPathDetailDto>($"/api/v1/learning-paths/{p1.Id}", JsonOpts);
        var p2Loaded = await _client.GetFromJsonAsync<LearningPathDetailDto>($"/api/v1/learning-paths/{p2.Id}", JsonOpts);
        Assert.Contains(p1Loaded!.Courses, c => c.CourseId == pyCourse.Id && c.IsRequired);
        Assert.Contains(p2Loaded!.Courses, c => c.CourseId == pyCourse.Id && !c.IsRequired);
    }

    [Fact]
    public async Task AssessmentEngine_HidesAnswersBeforeSubmission_TriggersRevisionOnFail_AndEnforcesMastery()
    {
        await RegisterAndAuthenticateAsync("mast");

        var courses = await _client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/v1/courses", JsonOpts);
        var csharp = courses!.First(c => c.Title == "C# Fundamentals");
        var detail = await _client.GetFromJsonAsync<CourseDetailDto>($"/api/v1/courses/{csharp.Id}", JsonOpts);
        // Module 3 has objective-only assessment questions (easy to auto-grade end-to-end)
        var mod3Topic = detail!.Modules[2].Topics[0];
        var topic = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{mod3Topic.Id}", JsonOpts);
        Assert.NotNull(topic);

        // 1. Completing lessons alone must NOT grant Mastered
        foreach (var l in topic.Lessons)
        {
            var compAfterLesson = await (await _client.PostAsync($"/api/v1/lessons/{l.Id}/complete?completed=true", null))
                .Content.ReadFromJsonAsync<TopicCompetencyDto>(JsonOpts);
            Assert.NotEqual(CompetencyStage.Mastered, compAfterLesson!.ComputedStage);
        }

        // 2. Starting assessment MUST NOT leak IsCorrect
        var assId = topic.Assessments[0].Id;
        var attemptRes = await _client.PostAsync($"/api/v1/assessments/{assId}/attempts", null);
        attemptRes.EnsureSuccessStatusCode();
        var active = (await attemptRes.Content.ReadFromJsonAsync<ActiveAttemptDto>(JsonOpts))!;
        Assert.All(active.Questions, q => Assert.All(q.Options, o => Assert.Null(o.IsCorrect)));

        // 3. Deliberately submit empty/wrong answers -> fail triggers NeedsRevision!
        var failRes = await _client.PostAsJsonAsync($"/api/v1/attempts/{active.AttemptId}/submit",
            new SubmitAttemptRequest(active.Questions.Select(q => new SubmitAnswerInput(q.QuestionId, [], "")).ToList()));
        failRes.EnsureSuccessStatusCode();
        var failResult = (await failRes.Content.ReadFromJsonAsync<AssessmentAttemptResultDto>(JsonOpts))!;
        Assert.False(failResult.Passed);
        Assert.NotEmpty(failResult.WeakTopics);

        var compAfterFail = await _client.GetFromJsonAsync<TopicCompetencyDto>($"/api/v1/competencies/topic/{topic.Id}", JsonOpts);
        Assert.Equal(CompetencyStage.NeedsRevision, compAfterFail!.ComputedStage);

        // 4. Pass the revision -> clears NeedsRevision
        var revisions = await _client.GetFromJsonAsync<List<RevisionItemDto>>("/api/v1/revisions", JsonOpts);
        var rev = revisions!.First(r => r.TopicId == topic.Id);
        (await _client.PostAsJsonAsync($"/api/v1/revisions/{rev.ScheduleId}/review",
            new SubmitRevisionRequest(4, RevisionOutcome.Passed, "Reviewed switch expressions and loop bounds"))).EnsureSuccessStatusCode();

        // 5. Submit passed independent coding exercise
        var ex = topic.CodingExercises[0];
        (await _client.PostAsJsonAsync("/api/v1/coding-lab/submissions", new CreateExerciseSubmissionRequest(
            ex.Id, "Implemented status classifier cleanly", "https://github.com/example/devpath-lab",
            "static string Classify(int c) => ...", ExerciseOutcome.Passed, "None", true))).EnsureSuccessStatusCode();

        // 6. Pass the assessment with correct options (using post-submission key from attempt 1)
        var attempt2 = await (await _client.PostAsync($"/api/v1/assessments/{assId}/attempts", null))
            .Content.ReadFromJsonAsync<ActiveAttemptDto>(JsonOpts);
        var correctAnswers = attempt2!.Questions.Select(q =>
        {
            var key = failResult.Answers.First(a => a.QuestionId == q.QuestionId);
            var rightIds = key.OptionsWithKey.Where(o => o.IsCorrect == true).Select(o => o.Id).ToList();
            return new SubmitAnswerInput(q.QuestionId, rightIds, "");
        }).ToList();

        var passResult = await (await _client.PostAsJsonAsync($"/api/v1/attempts/{attempt2.AttemptId}/submit",
            new SubmitAttemptRequest(correctAnswers))).Content.ReadFromJsonAsync<AssessmentAttemptResultDto>(JsonOpts);
        Assert.True(passResult!.Passed);

        // Still not Mastered until teach-back is written!
        var compBeforeTeachBack = await _client.GetFromJsonAsync<TopicCompetencyDto>($"/api/v1/competencies/topic/{topic.Id}", JsonOpts);
        Assert.Equal(CompetencyStage.Proficient, compBeforeTeachBack!.ComputedStage);

        // 7. Submit substantive teach-back explanation -> reaches Verified Mastered!
        var teachBack = "Guard clauses flatten deeply nested conditionals by returning early on invalid inputs. Switch expressions enforce exhaustive mapping with relational patterns, and foreach prevents off-by-one array indexing bugs while disallowing in-place list mutation during enumeration.";
        var masteredComp = await (await _client.PutAsJsonAsync($"/api/v1/competencies/topic/{topic.Id}/teach-back",
            new SubmitTeachBackRequest(teachBack, 5))).Content.ReadFromJsonAsync<TopicCompetencyDto>(JsonOpts);

        Assert.Equal(CompetencyStage.Mastered, masteredComp!.ComputedStage);
        Assert.True(masteredComp.IsVerifiedMastered);
    }

    [Fact]
    public async Task ProductivityAndPortfolio_StudySessions_DebuggingJournal_Projects_AndAnalyticsReflectRealRecords()
    {
        await RegisterAndAuthenticateAsync("prod");

        var topics = await _client.GetFromJsonAsync<List<TopicSummaryDto>>("/api/v1/topics", JsonOpts);
        var topic = topics!.First();

        // Study session start & stop
        var started = await (await _client.PostAsJsonAsync("/api/v1/study-sessions/start",
            new StartStudySessionRequest(topic.CourseId, topic.Id, StudySessionCategory.Coding, 25, "Practising C#")))
            .Content.ReadFromJsonAsync<StudySessionDto>(JsonOpts);
        Assert.True(started!.IsActive);

        var stopped = await (await _client.PostAsJsonAsync($"/api/v1/study-sessions/{started.Id}/stop",
            new StopStudySessionRequest(false, "", "Completed focus block", 25)))
            .Content.ReadFromJsonAsync<StudySessionDto>(JsonOpts);
        Assert.Equal(25, stopped!.DurationMinutes);

        // Debugging journal create + filter
        (await _client.PostAsJsonAsync("/api/v1/debugging-journal", new UpsertDebuggingRecordRequest(
            topic.Id, "NullReference in DTO mapping", "C#", "ASP.NET Core", "NullReference", DifficultyLevel.Beginner,
            "Endpoint crashed on null category", "System.NullReferenceException", "CoursesController.cs:40",
            "Missing Include(c => c.Category)", "Checked EF query", "Category nav property was null",
            "Added null-conditional operator", "Always enable nullable warnings", false, true))).EnsureSuccessStatusCode();

        var filteredDebug = await _client.GetFromJsonAsync<List<DebuggingRecordDto>>(
            "/api/v1/debugging-journal?language=C%23&errorCategory=NullReference", JsonOpts);
        Assert.Single(filteredDebug!);

        // Portfolio project + milestone + task + skill link
        var proj = await (await _client.PostAsJsonAsync("/api/v1/projects", new UpsertProjectRequest(
            "Billing API", "Production invoice service", ["C#", "PostgreSQL"], ["REST", "EF Core"],
            "https://github.com/example/billing", "", ProjectStatus.Active, null, null, "Concurrency", "Use xmin")))
            .Content.ReadFromJsonAsync<ProjectDto>(JsonOpts);

        (await _client.PostAsJsonAsync($"/api/v1/projects/{proj!.Id}/tasks",
            new UpsertProjectTaskRequest(null, "Add JWT Auth", true, 1))).EnsureSuccessStatusCode();
        var linkedProj = await (await _client.PostAsJsonAsync($"/api/v1/projects/{proj.Id}/skills",
            new CreateProjectSkillLinkRequest(topic.CourseId, null, topic.Id, "Applied program structure cleanly")))
            .Content.ReadFromJsonAsync<ProjectDto>(JsonOpts);
        Assert.Single(linkedProj!.SkillLinks);
        Assert.Equal(100.0, linkedProj.TaskCompletionPercent);

        // Dashboard & Analytics reflect real stored records
        var dash = await _client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOpts);
        Assert.Equal(25, dash!.TotalFocusedStudyMinutes);
        Assert.Equal(1, dash.CurrentStreakDays);

        var analytics = await _client.GetFromJsonAsync<AnalyticsOverviewDto>("/api/v1/analytics/overview", JsonOpts);
        Assert.Equal(1, analytics!.IndependentDebuggingCount);
        Assert.Equal(1, analytics.StudyDaysActiveLast30Days);

        // Invalid lookup returns clean 404 ProblemDetails
        var notFoundRes = await _client.GetAsync($"/api/v1/courses/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, notFoundRes.StatusCode);
    }

    [Fact]
    public async Task Authorization_CrossUserIsolation_PreventsReadingOrModifyingAnotherUsersData()
    {
        // Unauthenticated requests to new endpoints must return 401
        _client.DefaultRequestHeaders.Authorization = null;
        var unauthCheck = await _client.PostAsJsonAsync($"/api/v1/lesson-sections/{Guid.NewGuid()}/check", new CheckKnowledgeRequest(0));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthCheck.StatusCode);
        var unauthSync = await _client.PostAsync("/api/v1/curriculum/sync-starter-content", null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthSync.StatusCode);

        // User A setup
        var userA = await RegisterAndAuthenticateAsync("userA");
        var userACourses = await _client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/v1/courses", JsonOpts);
        var userACourse = userACourses!.First(c => c.Title == "C# Fundamentals");
        var userACourseDetail = await _client.GetFromJsonAsync<CourseDetailDto>($"/api/v1/courses/{userACourse.Id}", JsonOpts);
        var userATopicId = userACourseDetail!.Modules[0].Topics[0].Id;
        var userATopic = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{userATopicId}", JsonOpts);
        var userALessonId = userATopic!.Lessons[0].Id;
        var userAKcSectionId = userATopic.Lessons[0].Sections.First(s => s.SectionType == LessonSectionType.KnowledgeCheck).Id;
        var userAAssessmentId = userATopic.Assessments[0].Id;

        // Switch to User B
        var userB = await RegisterAndAuthenticateAsync("userB");
        var userBTopics = await _client.GetFromJsonAsync<List<TopicSummaryDto>>("/api/v1/topics", JsonOpts);
        var userBTopicId = userBTopics!.First().Id;
        var userBProject = await (await _client.PostAsJsonAsync("/api/v1/projects", new UpsertProjectRequest(
            "User B Project", "Private", ["C#"], [], "", "", ProjectStatus.Active, null, null, "", "")))
            .Content.ReadFromJsonAsync<ProjectDto>(JsonOpts);

        // User B must be blocked (404) from every single read/write/link attempt on User A's resources
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/courses/{userACourse.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/topics/{userATopicId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/v1/lesson-sections/{userAKcSectionId}/check", new CheckKnowledgeRequest(0))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync($"/api/v1/lessons/{userALessonId}/complete?completed=true", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/competencies/topic/{userATopicId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PutAsJsonAsync($"/api/v1/competencies/topic/{userATopicId}/teach-back", new SubmitTeachBackRequest("stolen", 5))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync($"/api/v1/assessments/{userAAssessmentId}/attempts", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/v1/assessments/{userAAssessmentId}/questions")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync("/api/v1/questions", new CreateQuestionRequest(
            userAAssessmentId, userBTopicId, QuestionType.TrueFalse, "Inject?", null, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync("/api/v1/study-sessions", new LogStudySessionRequest(
            userACourse.Id, null, StudySessionCategory.Learning, 20, null, false, "", ""))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync("/api/v1/debugging-journal", new UpsertDebuggingRecordRequest(
            userATopicId, "Leak", "C#", ".NET", "Auth", DifficultyLevel.Beginner, "Desc", null, null, null, null, null, null, null, false, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync($"/api/v1/projects/{userBProject!.Id}/skills",
            new CreateProjectSkillLinkRequest(null, null, userATopicId, "Hijack"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/v1/courses/{userACourse.Id}")).StatusCode);

        // Verify User A's course & topic are still untouched
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userA.Token);
        var checkA = await _client.GetAsync($"/api/v1/topics/{userATopicId}");
        checkA.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task SyncStarterContent_PopulatesEmptyModulesOnly_AndNeverOverwritesProgressCustomLessonsOrAssessments()
    {
        await RegisterAndAuthenticateAsync("syncsafe");

        var courses = await _client.GetFromJsonAsync<List<CourseSummaryDto>>("/api/v1/courses", JsonOpts);
        var csharp = courses!.First(c => c.Title == "C# Fundamentals");
        var detail = await _client.GetFromJsonAsync<CourseDetailDto>($"/api/v1/courses/{csharp.Id}", JsonOpts);

        // Customize Module 1: rename its topic, add a custom lesson, complete a lesson, and complete an assessment attempt
        var mod1TopicId = detail!.Modules[0].Topics[0].Id;
        var mod1Topic = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{mod1TopicId}", JsonOpts);
        var origLessonId = mod1Topic!.Lessons[0].Id;

        (await _client.PutAsJsonAsync($"/api/v1/topics/{mod1TopicId}", new UpdateTopicRequest(
            "My Custom Renamed C# Runtime Topic", mod1Topic.Description, mod1Topic.LearningObjectives,
            mod1Topic.Difficulty, mod1Topic.EstimatedMinutes, mod1Topic.SortOrder, mod1Topic.IsRequired,
            null, "Custom user notes", mod1Topic.RevisionSummaryMarkdown, null))).EnsureSuccessStatusCode();

        var customLesson = await (await _client.PostAsJsonAsync("/api/v1/lessons", new CreateLessonRequest(
            mod1TopicId, "My Personal Deep Dive Lesson", LessonType.ReadingMaterial, "Custom notes", 2, 15, null)))
            .Content.ReadFromJsonAsync<LessonDto>(JsonOpts);

        (await _client.PostAsync($"/api/v1/lessons/{origLessonId}/complete?completed=true", null)).EnsureSuccessStatusCode();

        // Complete an assessment attempt on Module 3 (objective auto-graded)
        var mod3TopicId = detail.Modules[2].Topics[0].Id;
        var mod3Topic = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{mod3TopicId}", JsonOpts);
        var assId = mod3Topic!.Assessments[0].Id;
        var active = await (await _client.PostAsync($"/api/v1/assessments/{assId}/attempts", null))
            .Content.ReadFromJsonAsync<ActiveAttemptDto>(JsonOpts);
        (await _client.PostAsJsonAsync($"/api/v1/attempts/{active!.AttemptId}/submit",
            new SubmitAttemptRequest(active.Questions.Select(q => new SubmitAnswerInput(q.QuestionId, [], "")).ToList()))).EnsureSuccessStatusCode();

        // Delete Module 20's topic to simulate an older account where Module 20 was previously empty
        var mod20TopicId = detail.Modules[19].Topics[0].Id;
        (await _client.DeleteAsync($"/api/v1/topics/{mod20TopicId}")).EnsureSuccessStatusCode();

        // Trigger Sync New Starter Lessons
        var syncRes = await _client.PostAsync("/api/v1/curriculum/sync-starter-content", null);
        syncRes.EnsureSuccessStatusCode();
        var syncJson = await syncRes.Content.ReadAsStringAsync();
        Assert.Contains("\"addedTopics\":1", syncJson);

        // Verify Module 1 was NOT duplicated or overwritten, and retains custom title, custom lesson, and completed lesson!
        var detailAfter = await _client.GetFromJsonAsync<CourseDetailDto>($"/api/v1/courses/{csharp.Id}", JsonOpts);
        Assert.Single(detailAfter!.Modules[0].Topics);
        Assert.Single(detailAfter.Modules[19].Topics); // Empty Module 20 WAS populated!

        var mod1After = await _client.GetFromJsonAsync<TopicDetailDto>($"/api/v1/topics/{mod1TopicId}", JsonOpts);
        Assert.Equal("My Custom Renamed C# Runtime Topic", mod1After!.Title);
        Assert.Equal("Custom user notes", mod1After.PersonalNotes);
        Assert.Contains(mod1After.Lessons, l => l.Id == customLesson!.Id && l.Title == "My Personal Deep Dive Lesson");
        Assert.True(mod1After.Lessons.First(l => l.Id == origLessonId).IsCompleted);

        // Verify completed assessment history on Module 3 is intact
        var history = await _client.GetFromJsonAsync<List<AssessmentAttemptSummaryDto>>($"/api/v1/attempts?assessmentId={assId}", JsonOpts);
        Assert.Single(history!);
    }
}
