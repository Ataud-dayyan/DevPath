namespace DevPath.Core.Enums;

public enum DifficultyLevel
{
    Beginner = 1,
    Intermediate = 2,
    Advanced = 3
}

public enum TopicTier
{
    Essential = 1,
    Applied = 2,
    Advanced = 3
}

public enum CourseStatus
{
    NotStarted = 0,
    Active = 1,
    Paused = 2,
    Completed = 3,
    Archived = 4
}

public enum TechnologyKind
{
    Language = 1,
    Framework = 2,
    Tool = 3,
    Database = 4,
    Cloud = 5,
    Discipline = 6
}

public enum LessonType
{
    ConceptualExplanation = 1,
    ReadingMaterial = 2,
    VideoResource = 3,
    Documentation = 4,
    CodingExercise = 5,
    Project = 6,
    DebuggingExercise = 7,
    KnowledgeAssessment = 8
}

public enum LessonSectionType
{
    Explanation = 1,
    Terminology = 2,
    CodeExample = 3,
    Walkthrough = 4,
    Diagram = 5,
    CommonMistakes = 6,
    KnowledgeCheck = 7,
    Summary = 8
}

public enum CompetencyStage
{
    NotStarted = 0,
    Learning = 1,
    Practising = 2,
    AssessmentPending = 3,
    NeedsRevision = 4,
    Proficient = 5,
    Mastered = 6
}

public enum QuestionType
{
    MultipleChoice = 1,
    MultipleAnswer = 2,
    TrueFalse = 3,
    ShortAnswer = 4,
    CodeOutputPrediction = 5,
    CodeCorrection = 6,
    PracticalCodingChallenge = 7,
    ScenarioBased = 8,
    DebuggingExercise = 9,
    WrittenExplanation = 10
}

public enum AttemptStatus
{
    InProgress = 1,
    PendingReview = 2,
    Graded = 3
}

public enum CodingExerciseCategory
{
    BuildFromScratch = 1,
    ModifyExisting = 2,
    DebugExisting = 3,
    RefactorCode = 4,
    ImplementFeature = 5,
    WriteAutomatedTests = 6,
    AnalyseCode = 7
}

public enum ExerciseOutcome
{
    InProgress = 1,
    Passed = 2,
    Partial = 3,
    Blocked = 4
}

public enum StudySessionCategory
{
    Learning = 1,
    Coding = 2,
    Revision = 3,
    Assessment = 4,
    Project = 5
}

public enum RevisionStatus
{
    Active = 1,
    Due = 2,
    Overdue = 3,
    Paused = 4
}

public enum RevisionOutcome
{
    Passed = 1,
    Struggled = 2,
    Failed = 3
}

public enum ProjectStatus
{
    Planned = 1,
    Active = 2,
    Completed = 3,
    Archived = 4
}
