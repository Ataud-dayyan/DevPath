using System.ComponentModel.DataAnnotations;
using DevPath.Core.Entities;
using DevPath.Core.Enums;

namespace DevPath.Core.DTOs;

public record CategoryDto(Guid Id, string Name, string Slug, string Description, int CourseCount);

public record CreateCategoryRequest(
    [Required, MaxLength(120)] string Name,
    [MaxLength(500)] string? Description);

public record TechnologyDto(Guid Id, string Name, TechnologyKind Kind, string Description);

public record CreateTechnologyRequest(
    [Required, MaxLength(120)] string Name,
    TechnologyKind Kind,
    [MaxLength(500)] string? Description);

public record LearningPathSummaryDto(
    Guid Id,
    string Title,
    string Description,
    string TargetDiscipline,
    double EstimatedHours,
    string CompletionCriteria,
    bool IsArchived,
    int TotalCourses,
    int RequiredCourses,
    int CompletedRequiredCourses,
    double ProgressPercent,
    DateTime CreatedAtUtc);

public record LearningPathCourseItemDto(
    Guid LinkId,
    Guid CourseId,
    string CourseTitle,
    string Technology,
    DifficultyLevel Difficulty,
    CourseStatus CourseStatus,
    double EstimatedHours,
    int SortOrder,
    bool IsRequired,
    Guid? PrerequisiteCourseId,
    string? PrerequisiteCourseTitle,
    double CourseProgressPercent,
    int MasteredTopics,
    int TotalTopics);

public record LearningPathDetailDto(
    Guid Id,
    string Title,
    string Description,
    string TargetDiscipline,
    double EstimatedHours,
    string CompletionCriteria,
    bool IsArchived,
    double ProgressPercent,
    List<LearningPathCourseItemDto> Courses,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public record CreateLearningPathRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    [MaxLength(150)] string? TargetDiscipline,
    [Range(0, 5000)] double EstimatedHours,
    string? CompletionCriteria);

public record UpdateLearningPathRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    [MaxLength(150)] string? TargetDiscipline,
    [Range(0, 5000)] double EstimatedHours,
    string? CompletionCriteria,
    bool IsArchived);

public record AttachCourseToPathRequest(
    [Required] Guid CourseId,
    int SortOrder,
    bool IsRequired = true,
    Guid? PrerequisiteCourseId = null);

public record ReorderItem(Guid Id, int SortOrder);

public record CourseSummaryDto(
    Guid Id,
    string Title,
    string Description,
    Guid? CategoryId,
    string? CategoryName,
    DifficultyLevel Difficulty,
    string Technology,
    List<string> LearningObjectives,
    string Prerequisites,
    double EstimatedHours,
    CourseStatus Status,
    bool IsEnrolled,
    bool IsArchived,
    DateTime? StartDateUtc,
    DateTime? CompletionDateUtc,
    int ModuleCount,
    int TopicCount,
    int CompletedLessonsCount,
    int TotalLessonsCount,
    int MasteredTopicsCount,
    double ProgressPercent,
    DateTime UpdatedAtUtc);

public record CourseDetailDto(
    Guid Id,
    string Title,
    string Description,
    Guid? CategoryId,
    string? CategoryName,
    DifficultyLevel Difficulty,
    string Technology,
    List<string> LearningObjectives,
    string Prerequisites,
    double EstimatedHours,
    CourseStatus Status,
    bool IsEnrolled,
    bool IsArchived,
    DateTime? StartDateUtc,
    DateTime? CompletionDateUtc,
    string PersonalNotes,
    MasteryRules DefaultMasteryRules,
    double ProgressPercent,
    List<ModuleSummaryDto> Modules,
    List<LearningResourceDto> Resources,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc);

public record CreateCourseRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    Guid? CategoryId,
    DifficultyLevel Difficulty,
    [MaxLength(120)] string? Technology,
    List<string>? LearningObjectives,
    string? Prerequisites,
    [Range(0, 2000)] double EstimatedHours,
    string? PersonalNotes,
    MasteryRules? DefaultMasteryRules);

public record UpdateCourseRequest(
    [Required, MaxLength(200)] string Title,
    string? Description,
    Guid? CategoryId,
    DifficultyLevel Difficulty,
    [MaxLength(120)] string? Technology,
    List<string>? LearningObjectives,
    string? Prerequisites,
    [Range(0, 2000)] double EstimatedHours,
    CourseStatus Status,
    string? PersonalNotes,
    MasteryRules? DefaultMasteryRules,
    bool IsArchived);

public record UpdateCourseStatusRequest(CourseStatus Status);
