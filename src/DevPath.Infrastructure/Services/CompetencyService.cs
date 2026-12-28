using DevPath.Core.Domain;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Infrastructure.Services;

public class CompetencyService(DevPathDbContext db)
{
    public async Task<TopicCompetency> GetOrCreateAsync(Guid userId, Guid topicId, CancellationToken ct = default)
    {
        var comp = await db.TopicCompetencies
            .FirstOrDefaultAsync(tc => tc.UserId == userId && tc.TopicId == topicId, ct);

        if (comp is not null) return comp;

        comp = new TopicCompetency
        {
            UserId = userId,
            TopicId = topicId,
            Stage = CompetencyStage.NotStarted
        };
        db.TopicCompetencies.Add(comp);
        await db.SaveChangesAsync(ct);
        return comp;
    }

    public async Task<TopicCompetencyDto> RecalculateAndGetDtoAsync(
        Guid userId,
        Guid topicId,
        bool forceNeedsRevision = false,
        CancellationToken ct = default)
    {
        var topic = await db.Topics
            .Include(t => t.Module).ThenInclude(m => m.Course)
            .Include(t => t.Lessons)
            .FirstOrDefaultAsync(t => t.Id == topicId, ct)
            ?? throw new KeyNotFoundException($"Topic '{topicId}' was not found.");

        var comp = await GetOrCreateAsync(userId, topicId, ct);
        var rules = MasteryEvaluator.ResolveRules(topic.MasteryRulesJson, topic.Module.Course.DefaultMasteryRulesJson);

        // 1. Learning completion from real LessonCompletions
        var lessonIds = topic.Lessons.Select(l => l.Id).ToList();
        var completedLessonsCount = lessonIds.Count == 0
            ? 0
            : await db.LessonCompletions.CountAsync(lc => lc.UserId == userId && lessonIds.Contains(lc.LessonId), ct);

        comp.LearningCompleted = lessonIds.Count > 0 && completedLessonsCount == lessonIds.Count;
        var hasAnyLessonProgress = completedLessonsCount > 0;

        // 2. Practical & independent implementation from real ExerciseSubmissions
        var passedSubmissions = await db.ExerciseSubmissions
            .Include(es => es.CodingExercise)
            .Where(es => es.UserId == userId &&
                         es.CodingExercise.TopicId == topicId &&
                         es.Outcome == ExerciseOutcome.Passed)
            .ToListAsync(ct);

        comp.PracticalCompleted = passedSubmissions.Count > 0;
        comp.IndependentImplementationCompleted = passedSubmissions.Any(s =>
            s.CompletedIndependently &&
            (s.CodingExercise.IsIndependentChallenge || s.CompletedIndependently));

        // 3. Assessment performance from real graded AssessmentAttempts
        var topicAssessmentIds = await db.Assessments
            .Where(a => a.TopicId == topicId)
            .Select(a => a.Id)
            .ToListAsync(ct);

        if (topicAssessmentIds.Count > 0)
        {
            var gradedAttempts = await db.AssessmentAttempts
                .Where(a => a.UserId == userId &&
                            topicAssessmentIds.Contains(a.AssessmentId) &&
                            a.Status == AttemptStatus.Graded)
                .ToListAsync(ct);

            if (gradedAttempts.Count > 0)
            {
                comp.BestAssessmentScorePercent = Math.Round(gradedAttempts.Max(a => a.ScorePercent), 1);
                comp.AssessmentPassed = gradedAttempts.Any(a =>
                    a.Passed && a.ScorePercent >= rules.MinimumAssessmentScorePercent);
            }
            else
            {
                comp.BestAssessmentScorePercent = null;
                comp.AssessmentPassed = false;
            }
        }
        else
        {
            // Also check per-question accuracy for this topic across multi-topic assessments
            var topicAnswers = await db.AttemptAnswers
                .Include(aa => aa.Attempt)
                .Include(aa => aa.Question)
                .Where(aa => aa.Attempt.UserId == userId &&
                             aa.Attempt.Status == AttemptStatus.Graded &&
                             aa.Question.TopicId == topicId &&
                             aa.PointsAwarded.HasValue)
                .ToListAsync(ct);

            if (topicAnswers.Count > 0)
            {
                var earned = topicAnswers.Sum(a => a.PointsAwarded ?? 0);
                var possible = topicAnswers.Sum(a => a.Question.Points);
                var pct = possible > 0 ? Math.Round(earned / possible * 100.0, 1) : 0;
                comp.BestAssessmentScorePercent = pct;
                comp.AssessmentPassed = pct >= rules.MinimumAssessmentScorePercent;
            }
        }

        // 4. Teach-back word-count verification
        comp.TeachBackCompleted = MasteryEvaluator.CountWords(comp.TeachBackText) >= rules.MinimumTeachBackWords;

        // 5. Evaluate stage strictly from evidence
        var eval = MasteryEvaluator.Evaluate(comp, rules, hasAnyLessonProgress, forceNeedsRevision);
        comp.Stage = eval.ComputedStage;

        if (eval.IsVerifiedMastered && comp.VerifiedMasteredAtUtc is null)
            comp.VerifiedMasteredAtUtc = DateTime.UtcNow;
        else if (!eval.IsVerifiedMastered)
            comp.VerifiedMasteredAtUtc = null;

        await db.SaveChangesAsync(ct);

        // 6. Auto-create spaced-repetition schedule once topic is learned/practised or needs revision
        if (comp.LearningCompleted || comp.Stage >= CompetencyStage.Practising || forceNeedsRevision)
        {
            await EnsureRevisionScheduleAsync(userId, topicId, forceDueNow: forceNeedsRevision, ct);
        }

        return MapToDto(topic.Title, comp, eval);
    }

    public async Task EnsureRevisionScheduleAsync(Guid userId, Guid topicId, bool forceDueNow = false, CancellationToken ct = default)
    {
        var schedule = await db.RevisionSchedules
            .FirstOrDefaultAsync(r => r.UserId == userId && r.TopicId == topicId, ct);

        if (schedule is null)
        {
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            var intervalsJson = string.IsNullOrWhiteSpace(user?.RevisionIntervalsJson)
                ? "[1,3,7,14,30]"
                : user.RevisionIntervalsJson;
            var intervals = RevisionScheduler.GetIntervals(intervalsJson);

            schedule = new RevisionSchedule
            {
                UserId = userId,
                TopicId = topicId,
                CurrentStepIndex = 0,
                IntervalsDaysJson = intervalsJson,
                NextDueAtUtc = forceDueNow ? DateTime.UtcNow : DateTime.UtcNow.AddDays(intervals[0]),
                Status = forceDueNow ? RevisionStatus.Due : RevisionStatus.Active
            };
            db.RevisionSchedules.Add(schedule);
            await db.SaveChangesAsync(ct);
        }
        else if (forceDueNow)
        {
            schedule.CurrentStepIndex = 0;
            schedule.ConsecutivePasses = 0;
            schedule.NextDueAtUtc = DateTime.UtcNow;
            schedule.Status = RevisionStatus.Due;
            await db.SaveChangesAsync(ct);
        }
    }

    public static TopicCompetencyDto BuildReadOnlyDto(
        Topic topic,
        Guid userId,
        TopicCompetency? existingComp,
        int completedLessonsCount,
        string? courseDefaultMasteryRulesJson)
    {
        var comp = existingComp ?? new TopicCompetency
        {
            UserId = userId,
            TopicId = topic.Id,
            Stage = CompetencyStage.NotStarted
        };

        var rules = MasteryEvaluator.ResolveRules(topic.MasteryRulesJson, courseDefaultMasteryRulesJson);
        var hasAnyLessonProgress = completedLessonsCount > 0;
        var eval = MasteryEvaluator.Evaluate(comp, rules, hasAnyLessonProgress, forceNeedsRevision: false);
        return MapToDto(topic.Title, comp, eval);
    }

    public static TopicCompetencyDto MapToDto(string topicTitle, TopicCompetency comp, MasteryEvaluationResult eval) =>
        new(
            TopicId: comp.TopicId,
            TopicTitle: topicTitle,
            ComputedStage: eval.ComputedStage,
            EffectiveStage: eval.EffectiveStage,
            IsVerifiedMastered: eval.IsVerifiedMastered,
            HasManualOverride: eval.HasManualOverride,
            ManualOverrideStage: comp.ManualOverrideStage,
            ManualOverrideReason: comp.ManualOverrideReason,
            ManualOverrideAtUtc: comp.ManualOverrideAtUtc,
            LearningCompleted: comp.LearningCompleted,
            PracticalCompleted: comp.PracticalCompleted,
            AssessmentPassed: comp.AssessmentPassed,
            BestAssessmentScorePercent: comp.BestAssessmentScorePercent,
            IndependentImplementationCompleted: comp.IndependentImplementationCompleted,
            TeachBackCompleted: comp.TeachBackCompleted,
            TeachBackText: comp.TeachBackText,
            ConfidenceRating: comp.ConfidenceRating,
            MasteryCompletionPercent: eval.CompletionPercent,
            MetRequirements: eval.MetRequirements,
            MissingRequirements: eval.MissingRequirements,
            LastRevisionAtUtc: comp.LastRevisionAtUtc,
            VerifiedMasteredAtUtc: comp.VerifiedMasteredAtUtc);
}
