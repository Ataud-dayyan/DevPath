using DevPath.Api.Extensions;
using DevPath.Core.Domain;
using DevPath.Core.DTOs;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using DevPath.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public class DashboardAndAnalyticsController(
    DevPathDbContext db,
    AdaptiveRecommendationService recommendationService) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardDto>> GetDashboard(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var now = DateTime.UtcNow;

        // Single lean projection for all active courses + their module/topic IDs (eliminates 2x duplicate full entity loads!)
        var courses = await db.Courses
            .AsNoTracking()
            .Where(c => c.UserId == userId && !c.IsArchived)
            .Select(c => new
            {
                c.Id,
                c.Status,
                Modules = c.Modules.Select(m => new LearningPathsController.ModuleTopicLite(
                    m.IsRequired,
                    m.Topics.Select(t => new LearningPathsController.TopicLite(t.Id, t.IsRequired)).ToList()
                )).ToList()
            })
            .ToListAsync(ct);

        var courseMap = courses.ToDictionary(c => c.Id);

        // Lean projection for active learning paths (reuses courseMap above!)
        var paths = await db.LearningPaths
            .AsNoTracking()
            .Where(p => p.UserId == userId && !p.IsArchived)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Description,
                p.TargetDiscipline,
                p.EstimatedHours,
                p.CompletionCriteria,
                p.IsArchived,
                p.CreatedAtUtc,
                CourseLinks = p.PathCourses.Select(pc => new { pc.CourseId, pc.IsRequired }).ToList()
            })
            .ToListAsync(ct);

        var enrolledCount = await db.CourseEnrolments.CountAsync(e => e.UserId == userId && e.Status != CourseStatus.Archived, ct);
        var comps = await db.TopicCompetencies.AsNoTracking().Where(c => c.UserId == userId).ToDictionaryAsync(c => c.TopicId, ct);

        var courseProgressMap = courses.ToDictionary(
            c => c.Id,
            c => LearningPathsController.ComputeCourseProgress(c.Status, c.Modules, comps));

        var allTopicIds = courses.SelectMany(c => c.Modules).SelectMany(m => m.Topics).Select(t => t.Id).ToList();
        var totalTopics = allTopicIds.Count;
        var completedOrMastered = allTopicIds.Count(tid =>
            comps.TryGetValue(tid, out var c) && c.EffectiveStage >= CompetencyStage.Proficient);
        var verifiedMastered = allTopicIds.Count(tid =>
            comps.TryGetValue(tid, out var c) && c.IsVerifiedMastered);

        var overallProgress = courses.Count == 0
            ? 0.0
            : Math.Round(courses.Average(c => courseProgressMap[c.Id]), 1);
        var verifiedMasteryPct = totalTopics == 0 ? 0.0 : Math.Round((double)verifiedMastered / totalTopics * 100.0, 1);
        var completedCoursesCount = courses.Count(c =>
            c.Status == CourseStatus.Completed || courseProgressMap[c.Id] >= 100.0);

        var dueRevisions = await db.RevisionSchedules
            .AsNoTracking()
            .Where(r => r.UserId == userId && r.Status != RevisionStatus.Paused && r.NextDueAtUtc <= now.AddDays(3))
            .OrderBy(r => r.NextDueAtUtc)
            .Take(8)
            .Select(r => new
            {
                r.Id,
                r.TopicId,
                TopicTitle = r.Topic.Title,
                CourseId = r.Topic.Module.CourseId,
                CourseTitle = r.Topic.Module.Course.Title,
                r.CurrentStepIndex,
                r.IntervalsDaysJson,
                r.NextDueAtUtc,
                r.ConsecutivePasses,
                r.LastReviewedAtUtc
            })
            .ToListAsync(ct);

        var awaitingRevisionCount = await db.RevisionSchedules.CountAsync(
            r => r.UserId == userId && r.Status != RevisionStatus.Paused && r.NextDueAtUtc <= now, ct);

        var studySummary = await StudySessionsController.ComputeSummaryAsync(db, userId, ct);

        var recentSessions = await db.StudySessions
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.StartedAtUtc)
            .Take(6)
            .Select(s => new StudySessionDto(
                s.Id, s.CourseId, s.Course != null ? s.Course.Title : null,
                s.TopicId, s.Topic != null ? s.Topic.Title : null,
                s.Category, s.StartedAtUtc, s.EndedAtUtc, s.DurationMinutes, s.FocusTargetMinutes,
                s.WasInterrupted, s.InterruptionNotes, s.SessionNotes, s.EndedAtUtc == null))
            .ToListAsync(ct);

        var recentAssessments = await db.AssessmentAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Take(6)
            .Select(a => new AssessmentAttemptSummaryDto(
                a.Id, a.AssessmentId, a.Assessment.Title, a.Assessment.Topic != null ? a.Assessment.Topic.Title : null,
                a.StartedAtUtc, a.SubmittedAtUtc, a.Status, a.ScorePercent, a.Passed))
            .ToListAsync(ct);

        var pathSummaries = paths.Select(p =>
        {
            var validLinks = p.CourseLinks.Where(l => courseMap.ContainsKey(l.CourseId)).ToList();
            var reqLinks = validLinks.Where(pc => pc.IsRequired).ToList();
            var target = reqLinks.Count > 0 ? reqLinks : validLinks;
            var avg = target.Count == 0 ? 0.0 : Math.Round(target.Average(l => courseProgressMap[l.CourseId]), 1);
            var compReq = reqLinks.Count(l => courseMap[l.CourseId].Status == CourseStatus.Completed || courseProgressMap[l.CourseId] >= 100.0);
            return new LearningPathSummaryDto(
                p.Id, p.Title, p.Description, p.TargetDiscipline, p.EstimatedHours, p.CompletionCriteria,
                p.IsArchived, p.CourseLinks.Count, reqLinks.Count, compReq, avg, p.CreatedAtUtc);
        }).ToList();

        var masteryDist = Enum.GetValues<CompetencyStage>().Select(stage =>
        {
            int count = stage == CompetencyStage.NotStarted
                ? allTopicIds.Count(tid => !comps.TryGetValue(tid, out var c) || c.EffectiveStage == CompetencyStage.NotStarted)
                : allTopicIds.Count(tid => comps.TryGetValue(tid, out var c) && c.EffectiveStage == stage);
            return new NamedMetricDto(stage.ToString(), count, count);
        }).ToList();

        var upcomingRevisionDtos = dueRevisions.Select(r => new RevisionItemDto(
            r.Id, r.TopicId, r.TopicTitle, r.CourseId, r.CourseTitle,
            comps.TryGetValue(r.TopicId, out var tc) ? tc.EffectiveStage : CompetencyStage.NotStarted,
            r.CurrentStepIndex, RevisionScheduler.GetIntervals(r.IntervalsDaysJson),
            r.NextDueAtUtc, r.NextDueAtUtc <= now ? RevisionStatus.Due : RevisionStatus.Active,
            r.NextDueAtUtc <= now, r.NextDueAtUtc <= now.AddHours(-24),
            r.ConsecutivePasses, r.LastReviewedAtUtc, string.Empty, [])).ToList();

        var recommendations = await recommendationService.BuildRecommendationsAsync(userId, 6, ct);

        return Ok(new DashboardDto(
            OverallProgressPercent: overallProgress,
            VerifiedMasteryPercent: verifiedMasteryPct,
            ActiveLearningPathsCount: paths.Count,
            EnrolledCoursesCount: enrolledCount,
            CompletedCoursesCount: completedCoursesCount,
            TopicsCompletedOrMasteredCount: completedOrMastered,
            TotalTopicsCount: totalTopics,
            TopicsAwaitingRevisionCount: awaitingRevisionCount,
            TotalFocusedStudyMinutes: studySummary.AllTimeMinutes,
            CurrentStreakDays: studySummary.CurrentStreakDays,
            ActiveLearningPaths: pathSummaries,
            RecentStudySessions: recentSessions,
            UpcomingRevisions: upcomingRevisionDtos,
            RecentAssessments: recentAssessments,
            MasteryDistribution: masteryDist,
            StudyLast14Days: studySummary.Last14Days,
            Recommendations: recommendations));
    }

    [HttpGet("analytics/overview")]
    public async Task<ActionResult<AnalyticsOverviewDto>> GetAnalyticsOverview(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var today = DateTime.UtcNow.Date;
        var start30 = today.AddDays(-29);

        var courses = await db.Courses
            .AsNoTracking()
            .Include(c => c.Modules).ThenInclude(m => m.Topics)
            .Where(c => c.UserId == userId && !c.IsArchived)
            .OrderBy(c => c.CreatedAtUtc)
            .ToListAsync(ct);

        var comps = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .ToDictionaryAsync(tc => tc.TopicId, ct);

        var courseCompletionTrends = courses
            .Select(c => new NamedMetricDto(c.Title, LearningPathsController.ComputeCourseProgress(c, comps), c.Modules.Sum(m => m.Topics.Count)))
            .ToList();

        var allTopics = courses.SelectMany(c => c.Modules.SelectMany(m => m.Topics.Select(t => new { Topic = t, CourseTitle = c.Title }))).ToList();

        var masteryDistribution = Enum.GetValues<CompetencyStage>().Select(stage =>
        {
            int count = stage == CompetencyStage.NotStarted
                ? allTopics.Count(x => !comps.TryGetValue(x.Topic.Id, out var c) || c.EffectiveStage == CompetencyStage.NotStarted)
                : allTopics.Count(x => comps.TryGetValue(x.Topic.Id, out var c) && c.EffectiveStage == stage);
            return new NamedMetricDto(stage.ToString(), count, count);
        }).ToList();

        var gradedAttempts = await db.AssessmentAttempts
            .AsNoTracking()
            .Include(a => a.Assessment)
            .Where(a => a.UserId == userId && a.Status == AttemptStatus.Graded)
            .OrderBy(a => a.SubmittedAtUtc)
            .Take(20)
            .ToListAsync(ct);

        var assessmentTrend = gradedAttempts
            .Select(a => new NamedMetricDto(
                $"{a.SubmittedAtUtc:MM-dd} {a.Assessment.Title}",
                a.ScorePercent,
                a.Passed ? 1 : 0))
            .ToList();

        // Real per-topic strength scores derived from assessments, exercises, debugging, and revisions
        var submissions = await db.ExerciseSubmissions
            .AsNoTracking()
            .Include(s => s.CodingExercise)
            .Where(s => s.UserId == userId)
            .ToListAsync(ct);

        var debugging = await db.DebuggingRecords
            .AsNoTracking()
            .Where(d => d.UserId == userId)
            .ToListAsync(ct);

        var revisionLogs = await db.RevisionLogs
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .ToListAsync(ct);

        var attemptAnswers = await db.AttemptAnswers
            .AsNoTracking()
            .Include(aa => aa.Attempt)
            .Include(aa => aa.Question)
            .Where(aa => aa.Attempt.UserId == userId && aa.Attempt.Status == AttemptStatus.Graded && aa.PointsAwarded.HasValue)
            .ToListAsync(ct);

        var strengths = new List<SubjectStrengthDto>();
        foreach (var item in allTopics)
        {
            var tid = item.Topic.Id;
            comps.TryGetValue(tid, out var tc);
            var stage = tc?.EffectiveStage ?? CompetencyStage.NotStarted;

            var tAnswers = attemptAnswers.Where(a => a.Question.TopicId == tid).ToList();
            double? avgScore = tAnswers.Count > 0 && tAnswers.Sum(a => a.Question.Points) > 0
                ? Math.Round(tAnswers.Sum(a => a.PointsAwarded ?? 0) / tAnswers.Sum(a => a.Question.Points) * 100.0, 1)
                : tc?.BestAssessmentScorePercent;

            var tSubs = submissions.Where(s => s.CodingExercise.TopicId == tid).ToList();
            double indepRatio = tSubs.Count == 0
                ? 0
                : Math.Round((double)tSubs.Count(s => s.Outcome == ExerciseOutcome.Passed && s.CompletedIndependently) / tSubs.Count * 100.0, 1);

            int debugCount = debugging.Count(d => d.TopicId == tid);
            int failedRevs = revisionLogs.Count(r => r.TopicId == tid && r.Outcome == RevisionOutcome.Failed);

            // Include topic if the user has any real activity on it
            if (stage == CompetencyStage.NotStarted && avgScore is null && tSubs.Count == 0 && debugCount == 0 && failedRevs == 0)
                continue;

            double stageScore = stage switch
            {
                CompetencyStage.Mastered => 95,
                CompetencyStage.Proficient => 78,
                CompetencyStage.AssessmentPending => 62,
                CompetencyStage.Practising => 48,
                CompetencyStage.Learning => 30,
                CompetencyStage.NeedsRevision => 22,
                _ => 10
            };

            double strength = (stageScore * 0.5)
                              + ((avgScore ?? stageScore) * 0.35)
                              + (indepRatio * 0.15)
                              - (failedRevs * 10.0)
                              - (debugging.Count(d => d.TopicId == tid && d.UsedExternalAssistance) * 5.0);
            strength = Math.Round(Math.Clamp(strength, 0, 100), 1);

            strengths.Add(new SubjectStrengthDto(tid, item.Topic.Title, item.CourseTitle, stage, avgScore, indepRatio, debugCount, failedRevs, strength));
        }

        var weakest = strengths.OrderBy(s => s.StrengthScore).Take(6).ToList();
        var strongest = strengths.OrderByDescending(s => s.StrengthScore).Take(6).ToList();

        var revSuccessPct = revisionLogs.Count == 0
            ? 0.0
            : Math.Round((double)revisionLogs.Count(r => r.Outcome == RevisionOutcome.Passed) / revisionLogs.Count * 100.0, 1);

        var sessions30 = await db.StudySessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.EndedAtUtc != null && s.StartedAtUtc.Date >= start30)
            .ToListAsync(ct);

        var consistency30 = Enumerable.Range(0, 30)
            .Select(offset => start30.AddDays(offset))
            .Select(d =>
            {
                var day = sessions30.Where(s => s.StartedAtUtc.Date == d).ToList();
                return new DailyStudyMetricDto(d.ToString("yyyy-MM-dd"), day.Sum(x => x.DurationMinutes), day.Count);
            }).ToList();

        var activeDays30 = consistency30.Count(d => d.Minutes > 0);
        var avgDaily30 = Math.Round(consistency30.Average(d => d.Minutes), 1);

        var totalExercises = await db.CodingExercises.CountAsync(e => e.Topic.Module.Course.UserId == userId, ct);
        var passedExercises = submissions.Where(s => s.Outcome == ExerciseOutcome.Passed).Select(s => s.CodingExerciseId).Distinct().Count();
        var indepSubs = submissions.Count(s => s.CompletedIndependently);
        var assistedSubs = submissions.Count(s => !s.CompletedIndependently);
        var indepDebug = debugging.Count(d => !d.UsedExternalAssistance);
        var assistedDebug = debugging.Count(d => d.UsedExternalAssistance);

        var recs = await recommendationService.BuildRecommendationsAsync(userId, 8, ct);

        return Ok(new AnalyticsOverviewDto(
            CourseCompletionTrends: courseCompletionTrends,
            MasteryDistribution: masteryDistribution,
            AssessmentPerformanceTrend: assessmentTrend,
            WeakestSubjects: weakest,
            StrongestSubjects: strongest,
            RevisionSuccessRatePercent: revSuccessPct,
            TotalRevisionsCompleted: revisionLogs.Count,
            StudyDaysActiveLast30Days: activeDays30,
            AverageDailyStudyMinutesLast30Days: avgDaily30,
            StudyConsistencyLast30Days: consistency30,
            PracticalExercisesPassed: passedExercises,
            PracticalExercisesTotal: totalExercises,
            IndependentSubmissionsCount: indepSubs,
            AssistedSubmissionsCount: assistedSubs,
            IndependentDebuggingCount: indepDebug,
            AssistedDebuggingCount: assistedDebug,
            AdaptiveRecommendations: recs));
    }
}
