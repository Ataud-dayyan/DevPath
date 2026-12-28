using DevPath.Api.Extensions;
using DevPath.Api.Middleware;
using DevPath.Core.Domain;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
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
public class AssessmentsController(DevPathDbContext db, CompetencyService competencyService) : ControllerBase
{
    [HttpGet("assessments")]
    public async Task<ActionResult<List<AssessmentSummaryDto>>> GetAll(
        [FromQuery] Guid? courseId = null,
        [FromQuery] Guid? topicId = null,
        [FromQuery] bool diagnosticOnly = false,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.Assessments
            .AsNoTracking()
            .Where(a =>
                (a.Course != null && a.Course.UserId == userId) ||
                (a.Topic != null && a.Topic.Module.Course.UserId == userId));

        if (diagnosticOnly)
            query = query.Where(a => a.IsDiagnosticPlacement);
        if (courseId.HasValue)
            query = query.Where(a => a.CourseId == courseId.Value || (a.Topic != null && a.Topic.Module.CourseId == courseId.Value));
        if (topicId.HasValue)
            query = query.Where(a => a.TopicId == topicId.Value);

        // Lean SQL projection: counts questions & summarizes attempts inside Postgres without transferring 385+ full questions
        var items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Select(a => new
            {
                a.Id,
                CourseId = a.CourseId ?? (a.Topic != null ? (Guid?)a.Topic.Module.CourseId : null),
                CourseTitle = a.Course != null ? a.Course.Title : (a.Topic != null ? a.Topic.Module.Course.Title : null),
                a.TopicId,
                TopicTitle = a.Topic != null ? a.Topic.Title : null,
                a.Title,
                a.Description,
                a.PassingScorePercent,
                a.TimeLimitMinutes,
                a.QuestionCountToDraw,
                a.RandomizeQuestions,
                a.IsDiagnosticPlacement,
                QuestionCount = a.Questions.Count(),
                AttemptCount = a.Attempts.Count(at => at.UserId == userId),
                BestScore = a.Attempts
                    .Where(at => at.UserId == userId && at.Status == AttemptStatus.Graded)
                    .Select(at => (double?)at.ScorePercent)
                    .Max(),
                HasPassed = a.Attempts.Any(at => at.UserId == userId && at.Status == AttemptStatus.Graded && at.Passed)
            })
            .ToListAsync(ct);

        var result = items.Select(a => new AssessmentSummaryDto(
            a.Id,
            a.CourseId,
            a.CourseTitle,
            a.TopicId,
            a.TopicTitle,
            a.Title,
            a.Description,
            a.PassingScorePercent,
            a.TimeLimitMinutes,
            a.QuestionCountToDraw,
            a.RandomizeQuestions,
            a.IsDiagnosticPlacement,
            a.QuestionCount,
            a.AttemptCount,
            a.BestScore.HasValue ? Math.Round(a.BestScore.Value, 1) : null,
            a.HasPassed)).ToList();

        return Ok(result);
    }

    [HttpPost("assessments")]
    public async Task<ActionResult<AssessmentSummaryDto>> CreateAssessment([FromBody] CreateAssessmentRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        Guid? resolvedCourseId = req.CourseId;

        if (req.TopicId.HasValue)
        {
            var topic = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
                .FirstOrDefaultAsync(t => t.Id == req.TopicId && t.Module.Course.UserId == userId, ct)
                ?? throw new KeyNotFoundException("Topic not found.");
            resolvedCourseId ??= topic.Module.CourseId;
        }
        else if (req.CourseId.HasValue)
        {
            if (!await db.Courses.AnyAsync(c => c.Id == req.CourseId && c.UserId == userId, ct))
                throw new KeyNotFoundException("Course not found.");
        }
        else
        {
            throw new DomainException("An assessment must belong to a course or a topic.");
        }

        var assessment = new Assessment
        {
            CourseId = resolvedCourseId,
            TopicId = req.TopicId,
            Title = req.Title.Trim(),
            Description = req.Description?.Trim() ?? string.Empty,
            PassingScorePercent = req.PassingScorePercent,
            TimeLimitMinutes = req.TimeLimitMinutes,
            QuestionCountToDraw = req.QuestionCountToDraw,
            RandomizeQuestions = req.RandomizeQuestions,
            IsDiagnosticPlacement = req.IsDiagnosticPlacement
        };
        db.Assessments.Add(assessment);
        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/assessments/{assessment.Id}", new AssessmentSummaryDto(
            assessment.Id, assessment.CourseId, null, assessment.TopicId, null,
            assessment.Title, assessment.Description, assessment.PassingScorePercent,
            assessment.TimeLimitMinutes, assessment.QuestionCountToDraw, assessment.RandomizeQuestions,
            assessment.IsDiagnosticPlacement, 0, 0, null, false));
    }

    [HttpDelete("assessments/{id:guid}")]
    public async Task<IActionResult> DeleteAssessment(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var assessment = await db.Assessments
            .Include(a => a.Course)
            .Include(a => a.Topic).ThenInclude(t => t!.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(a => a.Id == id &&
                ((a.Course != null && a.Course.UserId == userId) ||
                 (a.Topic != null && a.Topic.Module.Course.UserId == userId)), ct)
            ?? throw new KeyNotFoundException("Assessment not found.");

        db.Assessments.Remove(assessment);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- QUESTION BANK (NEVER EXPOSES ANSWER KEYS ON LEARNER GET ENDPOINT) ---
    [HttpGet("assessments/{assessmentId:guid}/questions")]
    public async Task<ActionResult<List<QuestionDto>>> GetQuestions(Guid assessmentId, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var owns = await db.Assessments.AnyAsync(a => a.Id == assessmentId &&
            ((a.Course != null && a.Course.UserId == userId) ||
             (a.Topic != null && a.Topic.Module.Course.UserId == userId)), ct);
        if (!owns) throw new KeyNotFoundException("Assessment not found.");

        var questions = await db.Questions
            .AsNoTracking()
            .Include(q => q.Topic)
            .Include(q => q.Options)
            .Where(q => q.AssessmentId == assessmentId)
            .OrderBy(q => q.CreatedAtUtc)
            .ToListAsync(ct);

        // Strictly omit IsCorrect, ReferenceAnswer, and ExplanationMarkdown before submission
        var dtos = questions.Select(q => new QuestionDto(
            q.Id, q.AssessmentId, q.TopicId, q.Topic.Title, q.QuestionType,
            q.PromptMarkdown, q.CodeSnippet, q.CodeLanguage, q.Difficulty, q.Points, q.RequiresManualGrading,
            q.Options.OrderBy(o => o.SortOrder).Select(o => new QuestionOptionDto(o.Id, o.Label, o.SortOrder, null)).ToList(),
            null,
            null)).ToList();

        return Ok(dtos);
    }

    [HttpPost("questions")]
    public async Task<ActionResult<QuestionDto>> CreateQuestion([FromBody] CreateQuestionRequest req, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var topic = await db.Topics.Include(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(t => t.Id == req.TopicId && t.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Topic not found.");

        if (req.AssessmentId.HasValue)
        {
            var ownsAssessment = await db.Assessments.AnyAsync(a => a.Id == req.AssessmentId.Value &&
                ((a.Course != null && a.Course.UserId == userId) ||
                 (a.Topic != null && a.Topic.Module.Course.UserId == userId)), ct);
            if (!ownsAssessment) throw new KeyNotFoundException("Assessment not found.");
        }

        var hasOptions = req.Options is { Count: > 0 };
        var defaultManual = !hasOptions && req.QuestionType is
            QuestionType.PracticalCodingChallenge or QuestionType.WrittenExplanation or
            QuestionType.ScenarioBased or QuestionType.DebuggingExercise or QuestionType.CodeCorrection or QuestionType.ShortAnswer;

        var question = new Question
        {
            AssessmentId = req.AssessmentId,
            TopicId = req.TopicId,
            QuestionType = req.QuestionType,
            PromptMarkdown = req.PromptMarkdown.Trim(),
            CodeSnippet = req.CodeSnippet ?? string.Empty,
            CodeLanguage = string.IsNullOrWhiteSpace(req.CodeLanguage) ? "csharp" : req.CodeLanguage.Trim(),
            ReferenceAnswer = req.ReferenceAnswer?.Trim() ?? string.Empty,
            ExplanationMarkdown = req.ExplanationMarkdown?.Trim() ?? string.Empty,
            Difficulty = req.Difficulty,
            Points = req.Points,
            RequiresManualGrading = req.RequiresManualGrading ?? defaultManual
        };

        db.Questions.Add(question);
        if (req.Options is not null)
        {
            int idx = 1;
            foreach (var opt in req.Options)
            {
                db.QuestionOptions.Add(new QuestionOption
                {
                    Question = question,
                    Label = opt.Label.Trim(),
                    IsCorrect = opt.IsCorrect,
                    SortOrder = opt.SortOrder > 0 ? opt.SortOrder : idx++
                });
            }
        }

        await db.SaveChangesAsync(ct);

        return Created($"/api/v1/questions/{question.Id}", new QuestionDto(
            question.Id, question.AssessmentId, question.TopicId, topic.Title, question.QuestionType,
            question.PromptMarkdown, question.CodeSnippet, question.CodeLanguage, question.Difficulty,
            question.Points, question.RequiresManualGrading,
            question.Options.OrderBy(o => o.SortOrder).Select(o => new QuestionOptionDto(o.Id, o.Label, o.SortOrder, o.IsCorrect)).ToList(),
            question.ReferenceAnswer, question.ExplanationMarkdown));
    }

    [HttpDelete("questions/{id:guid}")]
    public async Task<IActionResult> DeleteQuestion(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var q = await db.Questions.Include(x => x.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(x => x.Id == id && x.Topic.Module.Course.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Question not found.");

        db.Questions.Remove(q);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // --- ATTEMPTS (NEVER REVEALS ANSWERS BEFORE SUBMISSION) ---
    [HttpPost("assessments/{assessmentId:guid}/attempts")]
    public async Task<ActionResult<ActiveAttemptDto>> StartAttempt(Guid assessmentId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var assessment = await db.Assessments
            .Include(a => a.Questions).ThenInclude(q => q.Options)
            .Include(a => a.Questions).ThenInclude(q => q.Topic)
            .Include(a => a.Course)
            .Include(a => a.Topic).ThenInclude(t => t!.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(a => a.Id == assessmentId &&
                ((a.Course != null && a.Course.UserId == userId) ||
                 (a.Topic != null && a.Topic.Module.Course.UserId == userId)), ct)
            ?? throw new KeyNotFoundException("Assessment not found.");

        var pool = assessment.Questions.ToList();
        if (pool.Count == 0 && assessment.TopicId.HasValue)
        {
            pool = await db.Questions
                .Include(q => q.Options)
                .Include(q => q.Topic)
                .Where(q => q.TopicId == assessment.TopicId.Value)
                .ToListAsync(ct);
        }

        if (pool.Count == 0)
            throw new DomainException("This assessment has no questions yet. Add questions to the bank first.");

        if (assessment.RandomizeQuestions)
        {
            var rng = Random.Shared;
            pool = pool.OrderBy(_ => rng.Next()).ToList();
        }

        if (assessment.QuestionCountToDraw.HasValue && assessment.QuestionCountToDraw.Value < pool.Count)
            pool = pool.Take(assessment.QuestionCountToDraw.Value).ToList();

        var attempt = new AssessmentAttempt
        {
            UserId = userId,
            AssessmentId = assessment.Id,
            StartedAtUtc = DateTime.UtcNow,
            Status = AttemptStatus.InProgress,
            TotalPointsPossible = pool.Sum(q => q.Points)
        };
        db.AssessmentAttempts.Add(attempt);

        // Pre-register selected questions on the attempt so random draw is fixed for this attempt
        foreach (var q in pool)
        {
            db.AttemptAnswers.Add(new AttemptAnswer
            {
                Attempt = attempt,
                QuestionId = q.Id
            });
        }
        await db.SaveChangesAsync(ct);

        // Strictly omit IsCorrect, ReferenceAnswer, and ExplanationMarkdown!
        var questionViews = pool.Select(q => new AttemptQuestionViewDto(
            q.Id, q.TopicId, q.Topic.Title, q.QuestionType, q.PromptMarkdown,
            q.CodeSnippet, q.CodeLanguage, q.Difficulty, q.Points, q.RequiresManualGrading,
            q.Options.OrderBy(o => o.SortOrder)
                .Select(o => new QuestionOptionDto(o.Id, o.Label, o.SortOrder, null))
                .ToList())).ToList();

        return Created($"/api/v1/attempts/{attempt.Id}", new ActiveAttemptDto(
            attempt.Id, assessment.Id, assessment.Title, assessment.PassingScorePercent,
            assessment.TimeLimitMinutes, attempt.StartedAtUtc, questionViews));
    }

    [HttpPost("attempts/{attemptId:guid}/submit")]
    public async Task<ActionResult<AssessmentAttemptResultDto>> SubmitAttempt(
        Guid attemptId,
        [FromBody] SubmitAttemptRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var attempt = await db.AssessmentAttempts
            .Include(a => a.Assessment)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Options)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Assessment attempt not found.");

        if (attempt.Status != AttemptStatus.InProgress)
            throw new DomainException("This attempt has already been submitted.");

        var incomingByQ = req.Answers.ToDictionary(a => a.QuestionId);
        bool hasManualPending = false;

        foreach (var ans in attempt.Answers)
        {
            incomingByQ.TryGetValue(ans.QuestionId, out var submitted);
            ans.SelectedOptionIdsJson = JsonHelpers.Serialize(submitted?.SelectedOptionIds ?? []);
            ans.TextResponse = submitted?.TextResponse?.Trim() ?? string.Empty;

            var q = ans.Question;
            if (q.RequiresManualGrading)
            {
                ans.IsCorrect = null;
                ans.PointsAwarded = null;
                hasManualPending = true;
            }
            else if (q.Options.Count > 0)
            {
                var expectedIds = q.Options.Where(o => o.IsCorrect).Select(o => o.Id).OrderBy(x => x).ToList();
                var chosenIds = (submitted?.SelectedOptionIds ?? []).Distinct().OrderBy(x => x).ToList();
                var correct = expectedIds.Count > 0 && expectedIds.SequenceEqual(chosenIds);
                ans.IsCorrect = correct;
                ans.PointsAwarded = correct ? q.Points : 0;
                ans.EvaluatedAtUtc = DateTime.UtcNow;
            }
            else
            {
                // Auto-grade short exact answer if configured non-manual
                var expected = q.ReferenceAnswer.Trim();
                var correct = !string.IsNullOrEmpty(expected) &&
                              string.Equals(ans.TextResponse, expected, StringComparison.OrdinalIgnoreCase);
                ans.IsCorrect = correct;
                ans.PointsAwarded = correct ? q.Points : 0;
                ans.EvaluatedAtUtc = DateTime.UtcNow;
            }
        }

        attempt.SubmittedAtUtc = DateTime.UtcNow;
        attempt.Status = hasManualPending ? AttemptStatus.PendingReview : AttemptStatus.Graded;
        await FinalizeAttemptScoringAndCompetencyAsync(userId, attempt, ct);

        return Ok(BuildAttemptResultDto(attempt));
    }

    [HttpPost("attempts/{attemptId:guid}/grade")]
    public async Task<ActionResult<AssessmentAttemptResultDto>> ManualGradeAttempt(
        Guid attemptId,
        [FromBody] ManualGradeAttemptRequest req,
        CancellationToken ct)
    {
        var userId = User.GetUserId();
        var attempt = await db.AssessmentAttempts
            .Include(a => a.Assessment)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Options)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Assessment attempt not found.");

        if (attempt.Status == AttemptStatus.InProgress)
            throw new DomainException("Submit the attempt before grading.");

        var gradesById = req.Grades.ToDictionary(g => g.AttemptAnswerId);
        foreach (var ans in attempt.Answers)
        {
            if (gradesById.TryGetValue(ans.Id, out var g))
            {
                ans.IsCorrect = g.IsCorrect;
                ans.PointsAwarded = Math.Clamp(g.PointsAwarded, 0, ans.Question.Points);
                ans.ReviewerFeedback = g.ReviewerFeedback?.Trim() ?? string.Empty;
                ans.EvaluatedAtUtc = DateTime.UtcNow;
            }
        }

        var stillPending = attempt.Answers.Any(a => !a.PointsAwarded.HasValue);
        attempt.Status = stillPending ? AttemptStatus.PendingReview : AttemptStatus.Graded;
        await FinalizeAttemptScoringAndCompetencyAsync(userId, attempt, ct);

        return Ok(BuildAttemptResultDto(attempt));
    }

    [HttpGet("attempts")]
    public async Task<ActionResult<List<AssessmentAttemptSummaryDto>>> GetAttemptHistory(
        [FromQuery] Guid? assessmentId = null,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        var query = db.AssessmentAttempts
            .AsNoTracking()
            .Include(a => a.Assessment).ThenInclude(ass => ass.Topic)
            .Where(a => a.UserId == userId);

        if (assessmentId.HasValue)
            query = query.Where(a => a.AssessmentId == assessmentId.Value);

        var list = await query
            .OrderByDescending(a => a.StartedAtUtc)
            .Take(50)
            .Select(a => new AssessmentAttemptSummaryDto(
                a.Id, a.AssessmentId, a.Assessment.Title, a.Assessment.Topic != null ? a.Assessment.Topic.Title : null,
                a.StartedAtUtc, a.SubmittedAtUtc, a.Status, a.ScorePercent, a.Passed))
            .ToListAsync(ct);

        return Ok(list);
    }

    [HttpGet("attempts/{attemptId:guid}")]
    public async Task<ActionResult<AssessmentAttemptResultDto>> GetAttemptById(Guid attemptId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var attempt = await db.AssessmentAttempts
            .AsNoTracking()
            .Include(a => a.Assessment)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Options)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Assessment attempt not found.");

        if (attempt.Status == AttemptStatus.InProgress)
            throw new DomainException("Answers and feedback are only revealed after submitting the attempt.");

        return Ok(BuildAttemptResultDto(attempt));
    }

    private async Task FinalizeAttemptScoringAndCompetencyAsync(Guid userId, AssessmentAttempt attempt, CancellationToken ct)
    {
        var totalPossible = attempt.Answers.Sum(a => a.Question.Points);
        var totalEarned = attempt.Answers.Sum(a => a.PointsAwarded ?? 0);
        attempt.TotalPointsPossible = totalPossible;
        attempt.TotalPointsEarned = Math.Round(totalEarned, 2);
        attempt.ScorePercent = totalPossible > 0 ? Math.Round(totalEarned / totalPossible * 100.0, 1) : 0;
        attempt.Passed = attempt.Status == AttemptStatus.Graded &&
                         attempt.ScorePercent >= attempt.Assessment.PassingScorePercent;

        // Identify weak topics (< 70% accuracy on this attempt)
        var weakTopicIds = attempt.Answers
            .Where(a => a.PointsAwarded.HasValue)
            .GroupBy(a => a.Question.TopicId)
            .Where(g =>
            {
                var poss = g.Sum(x => x.Question.Points);
                var earn = g.Sum(x => x.PointsAwarded ?? 0);
                return poss > 0 && (earn / poss * 100.0) < 70.0;
            })
            .Select(g => g.Key)
            .ToList();

        attempt.WeakTopicIdsJson = JsonHelpers.Serialize(weakTopicIds);
        await db.SaveChangesAsync(ct);

        // Update affected topics' competencies & trigger revision when an assessment fails
        // (Skip for diagnostic placement assessments so beginners aren't marked NeedsRevision on future stages)
        if (attempt.Status == AttemptStatus.Graded && !attempt.Assessment.IsDiagnosticPlacement)
        {
            var affectedTopicIds = attempt.Answers.Select(a => a.Question.TopicId).Distinct().ToList();
            if (attempt.Assessment.TopicId.HasValue && !affectedTopicIds.Contains(attempt.Assessment.TopicId.Value))
                affectedTopicIds.Add(attempt.Assessment.TopicId.Value);

            foreach (var tid in affectedTopicIds)
            {
                var failedThisTopic = !attempt.Passed || weakTopicIds.Contains(tid);
                await competencyService.RecalculateAndGetDtoAsync(userId, tid, forceNeedsRevision: failedThisTopic, ct);
            }
        }
    }

    [HttpPost("assessments/placement/{attemptId:guid}/apply")]
    public async Task<ActionResult<object>> ApplyDiagnosticPlacement(Guid attemptId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var attempt = await db.AssessmentAttempts
            .Include(a => a.Assessment)
            .Include(a => a.Answers).ThenInclude(aa => aa.Question).ThenInclude(q => q.Topic).ThenInclude(t => t.Module).ThenInclude(m => m.Course)
            .FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId, ct)
            ?? throw new KeyNotFoundException("Assessment attempt not found.");

        if (!attempt.Assessment.IsDiagnosticPlacement || attempt.Status != AttemptStatus.Graded)
            throw new DomainException("Placement credit can only be applied from a graded diagnostic placement attempt.");

        var result = BuildAttemptResultDto(attempt);
        var skippableCourseIds = result.PlacementBreakdown
            .Where(s => s.Recommendation == "ReadyToSkip" && s.CourseId.HasValue)
            .Select(s => s.CourseId!.Value)
            .Distinct()
            .ToList();

        var refreshCourseIds = result.PlacementBreakdown
            .Where(s => s.Recommendation == "TargetedRefresh" && s.CourseId.HasValue)
            .Select(s => s.CourseId!.Value)
            .Distinct()
            .ToList();

        var missedRefreshTopicIds = result.TargetedRefreshTopics
            .Select(t => t.TopicId)
            .ToHashSet();

        int creditedTopics = 0;
        var allCreditableCourseIds = skippableCourseIds.Concat(refreshCourseIds).Distinct().ToList();
        if (allCreditableCourseIds.Count > 0)
        {
            var topicsToCredit = await db.Topics
                .Include(t => t.Module)
                .Where(t => allCreditableCourseIds.Contains(t.Module.CourseId) && t.Tier == TopicTier.Essential)
                .ToListAsync(ct);

            foreach (var topic in topicsToCredit)
            {
                // Keep missed targeted-refresh topics open so the learner can do a quick focused refresh
                if (missedRefreshTopicIds.Contains(topic.Id))
                    continue;

                var comp = await competencyService.GetOrCreateAsync(userId, topic.Id, ct);
                if (comp.EffectiveStage < CompetencyStage.Proficient)
                {
                    comp.ManualOverrideStage = CompetencyStage.Proficient;
                    comp.ManualOverrideReason = $"Diagnostic placement credit ({result.ScorePercent}% overall; demonstrated stage readiness).";
                    comp.ManualOverrideAtUtc = DateTime.UtcNow;
                    creditedTopics++;
                }
            }
        }

        // Queue any isolated missed lower-stage topics into Revision so the learner can refresh ONLY those topics
        int refreshTopicsQueued = 0;
        if (missedRefreshTopicIds.Count > 0)
        {
            var existingSchedules = await db.RevisionSchedules
                .Where(r => r.UserId == userId && missedRefreshTopicIds.Contains(r.TopicId))
                .ToDictionaryAsync(r => r.TopicId, ct);

            var now = DateTime.UtcNow;
            foreach (var tid in missedRefreshTopicIds)
            {
                if (existingSchedules.TryGetValue(tid, out var existing))
                {
                    existing.NextDueAtUtc = now;
                    existing.Status = RevisionStatus.Due;
                }
                else
                {
                    db.RevisionSchedules.Add(new RevisionSchedule
                    {
                        UserId = userId,
                        TopicId = tid,
                        CurrentStepIndex = 0,
                        IntervalsDaysJson = "[1,3,7,14,30]",
                        NextDueAtUtc = now,
                        Status = RevisionStatus.Due
                    });
                }
                refreshTopicsQueued++;
            }
        }

        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            creditedTopics,
            refreshTopicsQueued,
            recommendedStartingStage = result.RecommendedStartingStage
        });
    }

    private static AssessmentAttemptResultDto BuildAttemptResultDto(AssessmentAttempt attempt)
    {
        var weakTopics = attempt.Answers
            .Where(a => a.PointsAwarded.HasValue)
            .GroupBy(a => new { a.Question.TopicId, a.Question.Topic.Title })
            .Select(g =>
            {
                var poss = g.Sum(x => x.Question.Points);
                var earn = g.Sum(x => x.PointsAwarded ?? 0);
                var acc = poss > 0 ? Math.Round(earn / poss * 100.0, 1) : 0;
                return new WeakTopicSummaryDto(g.Key.TopicId, g.Key.Title, acc, g.Count(x => x.IsCorrect == false));
            })
            .Where(w => w.AccuracyPercent < 70.0 || w.IncorrectCount > 0)
            .OrderBy(w => w.AccuracyPercent)
            .ToList();

        var placementBreakdown = new List<PlacementStageRecommendationDto>();
        var targetedRefreshTopics = new List<PlacementRefreshTopicDto>();
        string? recommendedStage = null;
        string? placementSummary = null;

        if (attempt.Assessment.IsDiagnosticPlacement)
        {
            var stageGroups = attempt.Answers
                .Where(a => a.PointsAwarded.HasValue && a.Question.Topic?.Module?.Course != null)
                .GroupBy(a => new { a.Question.Topic.Module.Course.Id, a.Question.Topic.Module.Course.Title })
                .OrderBy(g => g.Key.Title)
                .Select(g =>
                {
                    var total = g.Count();
                    var correct = g.Count(x => x.IsCorrect == true);
                    var poss = g.Sum(x => x.Question.Points);
                    var earn = g.Sum(x => x.PointsAwarded ?? 0);
                    var acc = poss > 0 ? Math.Round(earn / poss * 100.0, 1) : 0;
                    var rawRec = acc >= 80.0 ? "ReadyToSkip" : acc >= 60.0 ? "ReviewRecommended" : "StartHere";
                    return new
                    {
                        g.Key.Id,
                        g.Key.Title,
                        Accuracy = acc,
                        Total = total,
                        Correct = correct,
                        RawRec = rawRec,
                        MissedAnswers = g.Where(x => x.IsCorrect != true).ToList()
                    };
                })
                .ToList();

            // Smart evaluation: if a learner passes higher stages (>= 80%) cleanly, do NOT force them to restart
            // at an earlier stage where they slipped on 1–2 questions; flag that stage for TargetedRefresh instead!
            int frontierIdx = stageGroups.Count; // default: past Stage 5 -> Stage 6
            var refinedRecs = new string[stageGroups.Count];

            for (int i = 0; i < stageGroups.Count; i++)
            {
                var st = stageGroups[i];
                if (st.RawRec == "ReadyToSkip")
                {
                    refinedRecs[i] = "ReadyToSkip";
                    continue;
                }

                var laterStages = stageGroups.Skip(i + 1).ToList();
                var laterReadyCount = laterStages.Count(x => x.RawRec == "ReadyToSkip");
                var allLaterReady = laterStages.Count > 0 && laterReadyCount == laterStages.Count;

                if (allLaterReady || laterReadyCount >= 2)
                {
                    // Learner proved strong competence in higher stages -> targeted refresh only, no full restart!
                    refinedRecs[i] = "TargetedRefresh";
                }
                else
                {
                    refinedRecs[i] = st.RawRec;
                    if (frontierIdx == stageGroups.Count)
                        frontierIdx = i;
                }
            }

            for (int i = 0; i < stageGroups.Count; i++)
            {
                var st = stageGroups[i];
                var rec = refinedRecs[i];
                var note = rec switch
                {
                    "ReadyToSkip" => $"Strong command ({st.Correct}/{st.Total} correct). Eligible for placement credit so you don't repeat basics.",
                    "TargetedRefresh" => $"You passed higher stages strongly ({st.Correct}/{st.Total} here). No need to restart this whole stage — just refresh the {st.MissedAnswers.Count} missed topic(s) below.",
                    "ReviewRecommended" => $"Partial familiarity ({st.Correct}/{st.Total}). Skim key lessons and reinforce missed topics before moving on.",
                    _ => $"Core growth area ({st.Correct}/{st.Total}). Best place to build step-by-step foundations."
                };

                placementBreakdown.Add(new PlacementStageRecommendationDto(
                    st.Title, st.Id, st.Accuracy, st.Total, st.Correct, rec, note));

                if (rec == "TargetedRefresh")
                {
                    var missedByTopic = st.MissedAnswers
                        .GroupBy(a => new { a.Question.TopicId, a.Question.Topic.Title })
                        .Select(mg => new PlacementRefreshTopicDto(
                            mg.Key.TopicId, st.Id, st.Title, mg.Key.Title, mg.Count()));
                    targetedRefreshTopics.AddRange(missedByTopic);
                }
            }

            recommendedStage = frontierIdx < stageGroups.Count
                ? stageGroups[frontierIdx].Title
                : "Stage 6: Production and Professional Engineering";

            var readyCount = placementBreakdown.Count(s => s.Recommendation == "ReadyToSkip");
            if (targetedRefreshTopics.Count > 0)
            {
                placementSummary = $"Strong performance ({attempt.ScorePercent}% overall, {readyCount} stage(s) ready to skip)! Because you aced higher stages, you do NOT need to restart from an earlier stage — start at {recommendedStage} and take a quick targeted refresher on the {targetedRefreshTopics.Count} specific topic(s) you missed.";
            }
            else if (readyCount == stageGroups.Count && stageGroups.Count > 0)
            {
                placementSummary = $"Outstanding ({attempt.ScorePercent}% overall)! You demonstrated readiness across all Stages 1–5. Apply placement credit to jump directly into {recommendedStage}.";
            }
            else if (readyCount > 0)
            {
                placementSummary = $"Solid foundation ({attempt.ScorePercent}% overall, {readyCount} stage(s) ready to skip). Apply placement credit for the stages you already know and start learning at {recommendedStage}.";
            }
            else
            {
                placementSummary = $"Great starting baseline ({attempt.ScorePercent}% overall). Begin at {recommendedStage} — every lesson starts from plain-English fundamentals and builds step by step.";
            }
        }

        var answerDtos = attempt.Answers.Select(a => new AttemptAnswerResultDto(
            a.Id, a.QuestionId, a.Question.TopicId, a.Question.Topic.Title, a.Question.QuestionType,
            a.Question.PromptMarkdown, a.Question.CodeSnippet, a.Question.Points, a.Question.RequiresManualGrading,
            JsonHelpers.DeserializeGuidList(a.SelectedOptionIdsJson), a.TextResponse,
            a.IsCorrect, a.PointsAwarded, a.ReviewerFeedback, a.Question.ReferenceAnswer,
            a.Question.ExplanationMarkdown,
            a.Question.Options.OrderBy(o => o.SortOrder)
                .Select(o => new QuestionOptionDto(o.Id, o.Label, o.SortOrder, o.IsCorrect)).ToList()
        )).ToList();

        return new AssessmentAttemptResultDto(
            attempt.Id, attempt.AssessmentId, attempt.Assessment.Title, attempt.Assessment.IsDiagnosticPlacement,
            attempt.StartedAtUtc, attempt.SubmittedAtUtc, attempt.Status, attempt.ScorePercent,
            attempt.Assessment.PassingScorePercent, attempt.TotalPointsEarned, attempt.TotalPointsPossible,
            attempt.Passed, recommendedStage, placementSummary, placementBreakdown, targetedRefreshTopics, weakTopics, answerDtos);
    }
}
