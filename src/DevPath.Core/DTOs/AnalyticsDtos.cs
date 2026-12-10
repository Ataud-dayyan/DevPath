using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record AdaptiveRecommendationDto(
    string RecommendationType, // Revision, Prerequisite, Practice, Assessment, NextTopic, Deepen
    string Priority,           // High, Medium, Normal
    string Title,
    string Reason,
    Guid? CourseId,
    Guid? TopicId,
    Guid? AssessmentId);

public record DashboardDto(
    double OverallProgressPercent,
    double VerifiedMasteryPercent,
    int ActiveLearningPathsCount,
    int EnrolledCoursesCount,
    int CompletedCoursesCount,
    int TopicsCompletedOrMasteredCount,
    int TotalTopicsCount,
    int TopicsAwaitingRevisionCount,
    int TotalFocusedStudyMinutes,
    int CurrentStreakDays,
    List<LearningPathSummaryDto> ActiveLearningPaths,
    List<StudySessionDto> RecentStudySessions,
    List<RevisionItemDto> UpcomingRevisions,
    List<AssessmentAttemptSummaryDto> RecentAssessments,
    List<NamedMetricDto> MasteryDistribution,
    List<DailyStudyMetricDto> StudyLast14Days,
    List<AdaptiveRecommendationDto> Recommendations);

public record AssessmentAttemptSummaryDto(
    Guid AttemptId,
    Guid AssessmentId,
    string AssessmentTitle,
    string? TopicTitle,
    DateTime StartedAtUtc,
    DateTime? SubmittedAtUtc,
    AttemptStatus Status,
    double ScorePercent,
    bool Passed);

public record SubjectStrengthDto(
    Guid TopicId,
    string TopicTitle,
    string CourseTitle,
    CompetencyStage Stage,
    double? AverageAssessmentScore,
    double IndependentExerciseRatio,
    int DebuggingIncidents,
    int FailedRevisions,
    double StrengthScore);

public record AnalyticsOverviewDto(
    List<NamedMetricDto> CourseCompletionTrends,
    List<NamedMetricDto> MasteryDistribution,
    List<NamedMetricDto> AssessmentPerformanceTrend,
    List<SubjectStrengthDto> WeakestSubjects,
    List<SubjectStrengthDto> StrongestSubjects,
    double RevisionSuccessRatePercent,
    int TotalRevisionsCompleted,
    int StudyDaysActiveLast30Days,
    double AverageDailyStudyMinutesLast30Days,
    List<DailyStudyMetricDto> StudyConsistencyLast30Days,
    int PracticalExercisesPassed,
    int PracticalExercisesTotal,
    int IndependentSubmissionsCount,
    int AssistedSubmissionsCount,
    int IndependentDebuggingCount,
    int AssistedDebuggingCount,
    List<AdaptiveRecommendationDto> AdaptiveRecommendations);
