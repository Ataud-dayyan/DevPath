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

        // 1. Overdue or due revisions (High priority) — lean projection
        var dueRevisions = await db.RevisionSchedules
            .AsNoTracking()
            .Where(r => r.UserId == userId && r.Status != RevisionStatus.Paused && r.NextDueAtUtc <= now)
            .OrderBy(r => r.NextDueAtUtc)
            .Take(3)
            .Select(r => new
            {
                r.TopicId,
                TopicTitle = r.Topic.Title,
                CourseId = r.Topic.Module.CourseId,
                r.NextDueAtUtc
            })
            .ToListAsync(ct);

        foreach (var rev in dueRevisions)
        {
            var daysOverdue = Math.Max(0, (int)(now - rev.NextDueAtUtc).TotalDays);
            recs.Add(new AdaptiveRecommendationDto(
                RecommendationType: "Revision",
                Priority: "High",
                Title: $"Revise: {rev.TopicTitle}",
                Reason: daysOverdue > 0
                    ? $"Overdue by {daysOverdue} day(s). Spaced recall protects long-term retention."
                    : "Scheduled for spaced-repetition review today.",
                CourseId: rev.CourseId,
                TopicId: rev.TopicId,
                AssessmentId: null));
        }

        // 2. Competencies (lean projection — avoids downloading markdown/notes!)
        var competencies = await db.TopicCompetencies
            .AsNoTracking()
            .Where(tc => tc.UserId == userId)
            .Select(tc => new
            {
                tc.TopicId,
                tc.Stage,
                tc.ManualOverrideStage,
                tc.IndependentImplementationCompleted,
                TopicTitle = tc.Topic.Title,
                CourseId = tc.Topic.Module.CourseId
            })
            .ToListAsync(ct);

        var effectiveStageByTopic = competencies.ToDictionary(
            c => c.TopicId,
            c => c.ManualOverrideStage ?? c.Stage);

        var weakTopics = competencies.Where(c => c.Stage == CompetencyStage.NeedsRevision).Take(2).ToList();
        if (weakTopics.Count > 0)
        {
            var weakIds = weakTopics.Select(w => w.TopicId).ToList();
            var weakPrereqs = await db.TopicPrerequisites
                .AsNoTracking()
                .Where(p => weakIds.Contains(p.TopicId))
                .Select(p => new
                {
                    p.TopicId,
                    p.PrerequisiteTopicId,
                    PrereqTitle = p.PrerequisiteTopic.Title,
                    PrereqCourseId = p.PrerequisiteTopic.Module.CourseId
                })
                .ToListAsync(ct);

            foreach (var weak in weakTopics)
            {
                var missingPrereq = weakPrereqs
                    .Where(p => p.TopicId == weak.TopicId)
                    .FirstOrDefault(p => !effectiveStageByTopic.TryGetValue(p.PrerequisiteTopicId, out var stage) || stage < CompetencyStage.Proficient);

                if (missingPrereq is not null)
                {
                    recs.Add(new AdaptiveRecommendationDto(
                        RecommendationType: "Prerequisite",
                        Priority: "High",
                        Title: $"Reinforce prerequisite: {missingPrereq.PrereqTitle}",
                        Reason: $"Needed before retrying '{weak.TopicTitle}' which currently needs revision.",
                        CourseId: missingPrereq.PrereqCourseId,
                        TopicId: missingPrereq.PrerequisiteTopicId,
                        AssessmentId: null));
                }
                else
                {
                    recs.Add(new AdaptiveRecommendationDto(
                        RecommendationType: "Practice",
                        Priority: "High",
                        Title: $"Revisit & practice: {weak.TopicTitle}",
                        Reason: "Recent assessment or revision flagged this topic as needing reinforcement.",
                        CourseId: weak.CourseId,
                        TopicId: weak.TopicId,
                        AssessmentId: null));
                }
            }
        }

        // 3. Topics ready for assessment (AssessmentPending) — single batched query
        var pendingAssessmentTopics = competencies
            .Where(c => c.Stage == CompetencyStage.AssessmentPending)
            .Take(2)
            .ToList();

        if (pendingAssessmentTopics.Count > 0)
        {
            var pendingIds = pendingAssessmentTopics.Select(p => p.TopicId).ToList();
            var assessmentMap = await db.Assessments
                .AsNoTracking()
                .Where(a => a.TopicId.HasValue && pendingIds.Contains(a.TopicId.Value))
                .GroupBy(a => a.TopicId!.Value)
                .Select(g => new { TopicId = g.Key, AssessmentId = g.Select(x => x.Id).FirstOrDefault() })
                .ToDictionaryAsync(x => x.TopicId, x => (Guid?)x.AssessmentId, ct);

            foreach (var pending in pendingAssessmentTopics)
            {
                assessmentMap.TryGetValue(pending.TopicId, out var assessmentId);
                recs.Add(new AdaptiveRecommendationDto(
                    RecommendationType: "Assessment",
                    Priority: "Medium",
                    Title: $"Take assessment: {pending.TopicTitle}",
                    Reason: "Learning and practical exercises are complete — verify understanding with an assessment.",
                    CourseId: pending.CourseId,
                    TopicId: pending.TopicId,
                    AssessmentId: assessmentId));
            }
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
                Title: $"Verify mastery: {prof.TopicTitle}",
                Reason: gap,
                CourseId: prof.CourseId,
                TopicId: prof.TopicId,
                AssessmentId: null));
        }

        // 5. Frequent assisted debugging topics — single batched lookup
        var assistedDebugTopics = await db.DebuggingRecords
            .AsNoTracking()
            .Where(d => d.UserId == userId && d.UsedExternalAssistance && d.TopicId.HasValue)
            .GroupBy(d => d.TopicId!.Value)
            .Select(g => new { TopicId = g.Key, Count = g.Count() })
            .Where(x => x.Count >= 2)
            .OrderByDescending(x => x.Count)
            .Take(2)
            .ToListAsync(ct);

        if (assistedDebugTopics.Count > 0)
        {
            var dbgIds = assistedDebugTopics.Select(d => d.TopicId).ToList();
            var dbgTopicInfo = await db.Topics
                .AsNoTracking()
                .Where(t => dbgIds.Contains(t.Id))
                .Select(t => new { t.Id, t.Title, CourseId = t.Module.CourseId })
                .ToDictionaryAsync(t => t.Id, ct);

            foreach (var dbg in assistedDebugTopics)
            {
                if (recs.Any(r => r.TopicId == dbg.TopicId)) continue;
                if (!dbgTopicInfo.TryGetValue(dbg.TopicId, out var topic)) continue;
                recs.Add(new AdaptiveRecommendationDto(
                    RecommendationType: "Practice",
                    Priority: "Medium",
                    Title: $"Build independence: {topic.Title}",
                    Reason: $"You recorded {dbg.Count} assisted debugging sessions on this topic. Try an independent exercise.",
                    CourseId: topic.CourseId,
                    TopicId: topic.Id,
                    AssessmentId: null));
            }
        }

        // 6. Next unstarted/in-progress topic with authored lessons — lean SQL projection!
        if (recs.Count < limit)
        {
            var pathCourseOrder = await db.LearningPathCourses
                .AsNoTracking()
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
                    .Where(t => candidateCourseIds.Contains(t.Module.CourseId) && t.Lessons.Any())
                    .Select(t => new
                    {
                        t.Id,
                        t.Title,
                        t.SortOrder,
                        ModuleTitle = t.Module.Title,
                        ModuleSortOrder = t.Module.SortOrder,
                        CourseId = t.Module.CourseId,
                        CourseTitle = t.Module.Course.Title,
                        LessonCount = t.Lessons.Count()
                    })
                    .ToListAsync(ct);

                var orderedTopics = allCandidateTopics
                    .OrderBy(t => courseOrderMap.TryGetValue(t.CourseId, out var ord) ? ord : 999)
                    .ThenBy(t => t.ModuleSortOrder)
                    .ThenBy(t => t.SortOrder)
                    .ToList();

                foreach (var t in orderedTopics)
                {
                    if (recs.Count >= limit) break;
                    if (recs.Any(r => r.TopicId == t.Id)) continue;
                    var stage = effectiveStageByTopic.TryGetValue(t.Id, out var st) ? st : CompetencyStage.NotStarted;
                    if (stage >= CompetencyStage.Proficient) continue;

                    recs.Add(new AdaptiveRecommendationDto(
                        RecommendationType: "NextTopic",
                        Priority: "Normal",
                        Title: stage == CompetencyStage.NotStarted
                            ? $"Start learning: {t.Title}"
                            : $"Continue: {t.Title}",
                        Reason: $"From {t.CourseTitle} — {t.ModuleTitle} ({t.LessonCount} interactive lesson(s) ready).",
                        CourseId: t.CourseId,
                        TopicId: t.Id,
                        AssessmentId: null));
                }
            }
        }

        return recs.Take(limit).ToList();
    }
}
