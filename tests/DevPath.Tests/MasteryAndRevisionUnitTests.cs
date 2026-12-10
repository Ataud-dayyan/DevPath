using DevPath.Core.Domain;
using DevPath.Core.Entities;
using DevPath.Core.Enums;
using DevPath.Infrastructure.Security;

namespace DevPath.Tests;

public class MasteryAndRevisionUnitTests
{
    [Fact]
    public void MasteryEvaluator_DoesNotAwardMastered_WhenOnlyLessonsCompleted()
    {
        var comp = new TopicCompetency
        {
            LearningCompleted = true,
            PracticalCompleted = false,
            AssessmentPassed = false,
            IndependentImplementationCompleted = false,
            TeachBackCompleted = false
        };

        var result = MasteryEvaluator.Evaluate(comp, new MasteryRules(), hasAnyLessonProgress: true);

        Assert.Equal(CompetencyStage.Practising, result.ComputedStage);
        Assert.False(result.IsVerifiedMastered);
        Assert.Contains(result.MissingRequirements, r => r.Contains("practical", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.MissingRequirements, r => r.Contains("assessment", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MasteryEvaluator_AwardsVerifiedMastered_OnlyWhenAllEvidenceSatisfied()
    {
        var comp = new TopicCompetency
        {
            LearningCompleted = true,
            PracticalCompleted = true,
            AssessmentPassed = true,
            BestAssessmentScorePercent = 88.0,
            IndependentImplementationCompleted = true,
            TeachBackCompleted = true,
            TeachBackText = string.Join(' ', Enumerable.Repeat("understanding", 30))
        };

        var result = MasteryEvaluator.Evaluate(comp, new MasteryRules(), hasAnyLessonProgress: true);

        Assert.Equal(CompetencyStage.Mastered, result.ComputedStage);
        Assert.Equal(CompetencyStage.Mastered, result.EffectiveStage);
        Assert.True(result.IsVerifiedMastered);
        Assert.Equal(100.0, result.CompletionPercent);
        Assert.Empty(result.MissingRequirements);
    }

    [Fact]
    public void MasteryEvaluator_KeepsManualOverrideSeparateFromVerifiedMastery()
    {
        var comp = new TopicCompetency
        {
            LearningCompleted = true,
            ManualOverrideStage = CompetencyStage.Mastered,
            ManualOverrideReason = "Prior production experience before starting DevPath."
        };

        var result = MasteryEvaluator.Evaluate(comp, new MasteryRules(), hasAnyLessonProgress: true);

        Assert.Equal(CompetencyStage.Practising, result.ComputedStage);
        Assert.Equal(CompetencyStage.Mastered, result.EffectiveStage);
        Assert.False(result.IsVerifiedMastered);
        Assert.True(result.HasManualOverride);
    }

    [Fact]
    public void RevisionScheduler_AdvancesOnPass_AndResetsWithNeedsRevisionOnFailure()
    {
        var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var schedule = new RevisionSchedule
        {
            CurrentStepIndex = 1,
            IntervalsDaysJson = "[1,3,7,14,30]",
            ConsecutivePasses = 1
        };

        var passed = RevisionScheduler.ComputeNextReview(schedule, RevisionOutcome.Passed, 4, now);
        Assert.Equal(2, passed.NewStepIndex);
        Assert.Equal(3, passed.IntervalBeforeDays);
        Assert.Equal(7, passed.IntervalAfterDays);
        Assert.Equal(now.AddDays(7), passed.NextDueAtUtc);
        Assert.False(passed.ShouldMarkNeedsRevision);

        var failed = RevisionScheduler.ComputeNextReview(schedule, RevisionOutcome.Failed, 1, now);
        Assert.Equal(0, failed.NewStepIndex);
        Assert.Equal(1, failed.IntervalAfterDays);
        Assert.Equal(0, failed.NewConsecutivePasses);
        Assert.True(failed.ShouldMarkNeedsRevision);
    }

    [Fact]
    public void PasswordHashService_GeneratesSaltedHashAndVerifiesProperly()
    {
        var hasher = new PasswordHashService();
        var hash1 = hasher.HashPassword("StrongPass!2026");
        var hash2 = hasher.HashPassword("StrongPass!2026");

        Assert.NotEqual(hash1, hash2);
        Assert.True(hasher.VerifyPassword("StrongPass!2026", hash1));
        Assert.False(hasher.VerifyPassword("WrongPass!2026", hash1));
    }

    [Fact]
    public void ConnectionStringHelper_NormalizesRenderInternalAndExternalPostgresUris()
    {
        var internalUri = "postgres://devpath_user:s%40ecret123@dpg-abc123-a/devpath";
        var internalConn = ConnectionStringHelper.NormalizePostgresConnectionString(internalUri);
        Assert.Contains("Host=dpg-abc123-a", internalConn);
        Assert.Contains("Port=5432", internalConn);
        Assert.Contains("Database=devpath", internalConn);
        Assert.Contains("Username=devpath_user", internalConn);
        Assert.Contains("Password=s@ecret123", internalConn);
        Assert.Contains("SSL Mode=Prefer", internalConn);

        var externalUri = "postgresql://user:pass@dpg-abc123-a.oregon-postgres.render.com:5432/devpath";
        var externalConn = ConnectionStringHelper.NormalizePostgresConnectionString(externalUri);
        Assert.Contains("Host=dpg-abc123-a.oregon-postgres.render.com", externalConn);
        Assert.Contains("SSL Mode=Require", externalConn);

        var kv = "Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=secret";
        Assert.Equal(kv, ConnectionStringHelper.NormalizePostgresConnectionString(kv));
    }

    [Fact]
    public void InteractivePayloadSanitizer_StripsSecrets_AndEvaluatesServerSideWithGuidedFeedback()
    {
        var raw = """{"prompt":"What is 2+2?","options":["3","4","5"],"correctIndex":1,"hint":"Count two pairs together carefully.","explanation":"2+2 equals 4."}""";

        var sanitized = InteractivePayloadSanitizer.StripSecrets(raw);
        using (var doc = System.Text.Json.JsonDocument.Parse(sanitized))
        {
            Assert.Equal("What is 2+2?", doc.RootElement.GetProperty("prompt").GetString());
            Assert.Equal(3, doc.RootElement.GetProperty("options").GetArrayLength());
            Assert.False(doc.RootElement.TryGetProperty("correctIndex", out _));
            Assert.False(doc.RootElement.TryGetProperty("explanation", out _));
            Assert.False(doc.RootElement.TryGetProperty("hint", out _));
        }
        Assert.DoesNotContain("correctIndex", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("explanation", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Count two pairs", sanitized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("equals 4", sanitized, StringComparison.OrdinalIgnoreCase);

        // Wrong answer must guide toward reasoning WITHOUT revealing CorrectIndex
        var wrong = InteractivePayloadSanitizer.EvaluateKnowledgeCheck(raw, 0);
        Assert.False(wrong.IsCorrect);
        Assert.Null(wrong.CorrectIndex);
        Assert.Equal("Count two pairs together carefully.", wrong.Feedback);

        // Right answer confirms CorrectIndex and reveals full explanation
        var right = InteractivePayloadSanitizer.EvaluateKnowledgeCheck(raw, 1);
        Assert.True(right.IsCorrect);
        Assert.Equal(1, right.CorrectIndex);
        Assert.Equal("2+2 equals 4.", right.Feedback);

        Assert.Throws<ArgumentOutOfRangeException>(() => InteractivePayloadSanitizer.EvaluateKnowledgeCheck(raw, 9));
    }
}
