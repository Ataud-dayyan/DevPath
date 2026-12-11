using DevPath.Core.DTOs;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Infrastructure.Services;

public class AdaptiveRecommendationService(DevPathDbContext db)
{
    public async Task<List<AdaptiveRecommendationDto>> BuildRecommendationsAsync(Guid userId, int limit = 8, CancellationToken ct = default)
    {
        var recs = new List<AdaptiveRecommendationDto>();
        var now = DateTime.UtcNow;

        // 1. Overdue or due revisions (High priority)
        var dueRevisions = await db.RevisionSchedules
            .AsNoTracking()
            .Include(r => r.Topic).ThenInclude(t => t.Module)
            .Where(r => r.UserId == userId && r.Status != RevisionStatus.Paused && r.NextDueAtUtc <= now)
            .OrderBy(r => r.NextDueAtUtc)
            .Take(3)
            .ToListAsync(ct);

        foreach (var rev in dueRevisions)
        {
            var daysOverdue = Math.Max(0, (int)(now - rev.NextDueAtUtc).TotalDays);
            recs.Add(new AdaptiveRecommendationDto(
                RecommendationType: "Revision",
                Priority: "High",
                Title: $"Revise: {rev.Topic.Title}",
                Reason: daysOverdue > 0
                    ? $"Overdue by {daysOverdue} day(s). Spaced recall protects long-term retention."
                    : "Scheduled for spaced-repetition review today.",
                CourseId: rev.Topic.Module.CourseId,
                TopicId: rev.TopicId,
                AssessmentId: null));
        }

        // 2. Topics marked NeedsRevision or failed assessments -> check prerequisites & weak areas
        var competencies = await db.TopicCompetencies
            .AsNoTracking()
            .Include(tc => tc.Topic).ThenInclude(t => t.Module)
            .Include(tc => tc.Topic).ThenInclude(t => t.Prerequisites).ThenInclude(p => p.PrerequisiteTopic).ThenInclude(pt => pt.Module)
            .Where(tc => tc.UserId == userId)
            .ToListAsync(ct);

        var compByTopic = competencies.ToDictionary(c => c.TopicId);

        foreach (var weak in competencies.Where(c => c.Stage == CompetencyStage.NeedsRevision).Take(2))
        {
            // Check if any prerequisite topic is not yet Proficient/Mastered
            var missingPrereq = weak.Topic.Prerequisites
                .Select(p => p.PrerequisiteTopic)
                .FirstOrDefault(pt => !compByTopic.TryGetValue(pt.Id, out var pc) || pc.EffectiveStage < CompetencyStage.Proficient);

            if (missingPrereq is not null)
            {
                recs.Add(new AdaptiveRecommendationDto(
                    RecommendationType: "Prerequisite",
                    Priority: "High",
                    Title: $"Reinforce prerequisite: {missingPrereq.Title}",
                    Reason: $"Needed before retrying '{weak.Topic.Title}' which currently needs revision.",
                    CourseId: missingPrereq.Module.CourseId,
                    TopicId: missingPrereq.Id,
                    AssessmentId: null));
            }
            else
            {
                recs.Add(new AdaptiveRecommendationDto(
                    RecommendationType: "Practice",
                    Priority: "High",
                    Title: $"Revisit & practice: {weak.Topic.Title}",
                    Reason: "Recent assessment or revision flagged this topic as needing reinforcement.",
                    CourseId: weak.Topic.Module.CourseId,
                    TopicId: weak.TopicId,
                    AssessmentId: null));
            }
        }

        // 3. Topics ready for assessment (AssessmentPending)
        var pendingAssessmentTopics = competencies
            .Where(c => c.Stage == CompetencyStage.AssessmentPending)
            .Take(2)
            .ToList();

        foreach (var pending in pendingAssessmentTopics)
        {
            var assessmentId = await db.Assessments
                .Where(a => a.TopicId == pending.TopicId)
                .Select(a => (Guid?)a.Id)
                .FirstOrDefaultAsync(ct);

            recs.Add(new AdaptiveRecommendationDto(
                RecommendationType: "Assessment",
                Priority: "Medium",
                Title: $"Take assessment: {pending.Topic.Title}",
                Reason: "Learning and practical exercises are complete — verify understanding with an assessment.",
                CourseId: pending.Topic.Module.CourseId,
                TopicId: pending.TopicId,
                AssessmentId: assessmentId));
        }

        // 4. Topics Proficient but missing independent challenge or teach-back
        foreach (var prof in competencies.Where(c => c.Stage == CompetencyStage.Proficient).Take(2))
        {
            var gap = !prof.IndependentImplementationCompleted
                ? "Complete an independent coding challenge without external assistance."
                : "Write a clear teach-back explanation in your own words to verify mastery.";
            recs.Add(new AdaptiveRecommendationDto(
                RecommendationType: "Deepen",
                Priority: "Medium",
                Title: $"Verify mastery: {prof.Topic.Title}",
                Reason: gap,
                CourseId: prof.Topic.Module.CourseId,
                TopicId: prof.TopicId,
                AssessmentId: null));
        }

        // 5. Frequent assisted debugging topics -> recommend more practical exercises
        var assistedDebugTopicIds = await db.DebuggingRecords
            .AsNoTracking()
            .Where(d => d.UserId == userId && d.UsedExternalAssistance && d.TopicId.HasValue)
            .GroupBy(d => d.TopicId!.Value)
            .Select(g => new { TopicId = g.Key, Count = g.Count() })
            .Where(x => x.Count >= 2)
            .OrderByDescending(x => x.Count)
            .Take(2)
            .ToListAsync(ct);

        foreach (var dbg in assistedDebugTopicIds)
        {
            if (recs.Any(r => r.TopicId == dbg.TopicId)) continue;
            var topic = await db.Topics.AsNoTracking().Include(t => t.Module).FirstOrDefaultAsync(t => t.Id == dbg.TopicId, ct);
            if (topic is null) continue;
            recs.Add(new AdaptiveRecommendationDto(
                RecommendationType: "Practice",
                Priority: "Medium",
                Title: $"Build independence: {topic.Title}",
                Reason: $"You recorded {dbg.Count} assisted debugging sessions on this topic. Try an independent exercise.",
                CourseId: topic.Module.CourseId,
                TopicId: topic.Id,
                AssessmentId: null));
        }

        // 6. Next unstarted/in-progress topic with authored lessons in path order (skipping Proficient/Mastered placement-credited topics!)
        var pathCourseOrder = await db.LearningPathCourses
            .AsNoTracking()
            .Include(lpc => lpc.LearningPath)
            .Where(lpc => lpc.LearningPath.UserId == userId && !lpc.LearningPath.IsArchived)
            .OrderBy(lpc => lpc.SortOrder)
            .Select(lpc => new { lpc.CourseId, lpc.SortOrder })
            .ToListAsync(ct);

        var courseOrderMap = pathCourseOrder
            .GroupBy(x => x.CourseId)
            .ToDictionary(g => g.Key, g => g.Min(x => x.SortOrder));

        var candidateCourseIds = pathCourseOrder.Select(x => x.CourseId).Distinct().ToList();
        if (candidateCourseIds.Count == 0)
        {
            candidateCourseIds = await db.Courses
                .AsNoTracking()
                .Where(c => c.UserId == userId && !c.IsArchived)
                .OrderBy(c => c.CreatedAtUtc)
                .Select(c => c.Id)
                .ToListAsync(ct);
        }

        if (candidateCourseIds.Count > 0)
        {
            var allCandidateTopics = await db.Topics
                .AsNoTracking()
                .Include(t => t.Module).ThenInclude(m => m.Course)
                .Include(t => t.Lessons)
                .Where(t => candidateCourseIds.Contains(t.Module.CourseId) && t.Lessons.Any())
                .ToListAsync(ct);

            var orderedTopics = allCandidateTopics
                .OrderBy(t => courseOrderMap.TryGetValue(t.Module.CourseId, out var ord) ? ord : 999)
                .ThenBy(t => t.Module.SortOrder)
                .ThenBy(t => t.SortOrder)
                .ToList();

            foreach (var t in orderedTopics)
            {
                if (recs.Count >= limit) break;
                if (recs.Any(r => r.TopicId == t.Id)) continue;
                var stage = compByTopic.TryGetValue(t.Id, out var c) ? c.EffectiveStage : CompetencyStage.NotStarted;
                // Skip topics already Proficient (e.g., via Placement Credit) or Mastered
                if (stage >= CompetencyStage.Proficient) continue;

                recs.Add(new AdaptiveRecommendationDto(
                    RecommendationType: "NextTopic",
                    Priority: "Normal",
                    Title: stage == CompetencyStage.NotStarted
                        ? $"Start learning: {t.Title}"
                        : $"Continue: {t.Title}",
                    Reason: $"From {t.Module.Course.Title} — {t.Module.Title} ({t.Lessons.Count} interactive lesson(s) ready).",
                    CourseId: t.Module.CourseId,
                    TopicId: t.Id,
                    AssessmentId: null));
            }
        }

        return recs.Take(limit).ToList();
    }
}
