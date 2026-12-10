using DevPath.Core.Entities;
using DevPath.Core.Enums;

namespace DevPath.Core.Domain;

public record RevisionStepResult(
    int NewStepIndex,
    int IntervalBeforeDays,
    int IntervalAfterDays,
    DateTime NextDueAtUtc,
    int NewConsecutivePasses,
    bool ShouldMarkNeedsRevision);

public static class RevisionScheduler
{
    public static readonly int[] DefaultIntervals = [1, 3, 7, 14, 30];

    public static List<int> GetIntervals(string? intervalsJson)
    {
        var list = JsonHelpers.DeserializeIntList(intervalsJson, DefaultIntervals);
        return list.Count > 0 ? list : DefaultIntervals.ToList();
    }

    public static RevisionStepResult ComputeNextReview(
        RevisionSchedule schedule,
        RevisionOutcome outcome,
        int recallRating,
        DateTime nowUtc)
    {
        var intervals = GetIntervals(schedule.IntervalsDaysJson);
        var currentIndex = Math.Clamp(schedule.CurrentStepIndex, 0, intervals.Count - 1);
        var intervalBefore = intervals[currentIndex];

        int newIndex;
        int intervalAfter;
        int consecutivePasses;
        bool needsRevision = false;

        switch (outcome)
        {
            case RevisionOutcome.Passed:
                consecutivePasses = schedule.ConsecutivePasses + 1;
                if (currentIndex < intervals.Count - 1)
                {
                    newIndex = currentIndex + 1;
                    intervalAfter = intervals[newIndex];
                }
                else
                {
                    newIndex = intervals.Count - 1;
                    intervalAfter = recallRating >= 5
                        ? Math.Min(90, (int)Math.Round(intervalBefore * 1.5))
                        : intervalBefore;
                }
                break;

            case RevisionOutcome.Struggled:
                consecutivePasses = 0;
                newIndex = Math.Max(0, currentIndex - 1);
                intervalAfter = intervals[newIndex];
                break;

            case RevisionOutcome.Failed:
            default:
                consecutivePasses = 0;
                newIndex = 0;
                intervalAfter = intervals[0];
                needsRevision = true;
                break;
        }

        return new RevisionStepResult(
            NewStepIndex: newIndex,
            IntervalBeforeDays: intervalBefore,
            IntervalAfterDays: intervalAfter,
            NextDueAtUtc: nowUtc.AddDays(intervalAfter),
            NewConsecutivePasses: consecutivePasses,
            ShouldMarkNeedsRevision: needsRevision);
    }
}
