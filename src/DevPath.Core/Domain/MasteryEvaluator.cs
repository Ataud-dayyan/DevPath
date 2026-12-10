using System.Text.Json;
using DevPath.Core.Entities;
using DevPath.Core.Enums;

namespace DevPath.Core.Domain;

public record MasteryEvaluationResult(
    CompetencyStage ComputedStage,
    CompetencyStage EffectiveStage,
    bool IsVerifiedMastered,
    bool HasManualOverride,
    double CompletionPercent,
    List<string> MetRequirements,
    List<string> MissingRequirements);

public static class MasteryEvaluator
{
    public static MasteryRules ResolveRules(string? topicRulesJson, string? courseRulesJson)
    {
        if (!string.IsNullOrWhiteSpace(topicRulesJson))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<MasteryRules>(topicRulesJson, JsonHelpers.DefaultOptions);
                if (parsed is not null) return parsed;
            }
            catch { /* fall through */ }
        }

        if (!string.IsNullOrWhiteSpace(courseRulesJson))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<MasteryRules>(courseRulesJson, JsonHelpers.DefaultOptions);
                if (parsed is not null) return parsed;
            }
            catch { /* fall through */ }
        }

        return new MasteryRules();
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    public static MasteryEvaluationResult Evaluate(
        TopicCompetency competency,
        MasteryRules rules,
        bool hasAnyLessonProgress = false,
        bool forceNeedsRevision = false)
    {
        var met = new List<string>();
        var missing = new List<string>();

        if (rules.RequireLearningComplete)
        {
            if (competency.LearningCompleted) met.Add("Learning materials completed");
            else missing.Add("Complete all lessons for this topic");
        }

        if (rules.RequirePracticalExercise)
        {
            if (competency.PracticalCompleted) met.Add("Practical exercise passed");
            else missing.Add("Complete and pass a practical coding exercise");
        }

        if (rules.RequireAssessmentPass)
        {
            var scoreOk = competency.AssessmentPassed &&
                          (competency.BestAssessmentScorePercent ?? 0) >= rules.MinimumAssessmentScorePercent;
            if (scoreOk) met.Add($"Assessment passed (>= {rules.MinimumAssessmentScorePercent:0}%)");
            else missing.Add($"Pass knowledge assessment (>= {rules.MinimumAssessmentScorePercent:0}%)");
        }

        if (rules.RequireIndependentImplementation)
        {
            if (competency.IndependentImplementationCompleted) met.Add("Independent implementation demonstrated");
            else missing.Add("Complete an independent coding challenge without assistance");
        }

        if (rules.RequireTeachBack)
        {
            var words = CountWords(competency.TeachBackText);
            if (competency.TeachBackCompleted && words >= rules.MinimumTeachBackWords)
                met.Add($"Concept explained in own words ({words} words)");
            else
                missing.Add($"Write an explanation in your own words (min {rules.MinimumTeachBackWords} words)");
        }

        var totalReq = met.Count + missing.Count;
        var pct = totalReq == 0 ? 0.0 : Math.Round((double)met.Count / totalReq * 100.0, 1);

        CompetencyStage computed;
        if (forceNeedsRevision || competency.Stage == CompetencyStage.NeedsRevision && missing.Count > 0)
        {
            computed = CompetencyStage.NeedsRevision;
        }
        else if (totalReq > 0 && missing.Count == 0)
        {
            computed = CompetencyStage.Mastered;
        }
        else
        {
            var learningDone = !rules.RequireLearningComplete || competency.LearningCompleted;
            var practicalDone = !rules.RequirePracticalExercise || competency.PracticalCompleted;
            var assessmentDone = !rules.RequireAssessmentPass ||
                                 (competency.AssessmentPassed && (competency.BestAssessmentScorePercent ?? 0) >= rules.MinimumAssessmentScorePercent);

            if (learningDone && practicalDone && assessmentDone)
            {
                computed = CompetencyStage.Proficient;
            }
            else if (learningDone && practicalDone)
            {
                computed = CompetencyStage.AssessmentPending;
            }
            else if (competency.LearningCompleted || competency.PracticalCompleted || competency.IndependentImplementationCompleted)
            {
                computed = CompetencyStage.Practising;
            }
            else if (hasAnyLessonProgress || competency.TeachBackCompleted || competency.ConfidenceRating > 0)
            {
                computed = CompetencyStage.Learning;
            }
            else
            {
                computed = CompetencyStage.NotStarted;
            }
        }

        var effective = competency.ManualOverrideStage ?? computed;
        return new MasteryEvaluationResult(
            ComputedStage: computed,
            EffectiveStage: effective,
            IsVerifiedMastered: computed == CompetencyStage.Mastered,
            HasManualOverride: competency.ManualOverrideStage.HasValue,
            CompletionPercent: pct,
            MetRequirements: met,
            MissingRequirements: missing);
    }
}
