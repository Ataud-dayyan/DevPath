# DevPath — Architecture Decision Records (ADRs)

## ADR-001: Modular Monolith with Three-Project Separation
- **Decision**: Structure DevPath as a single ASP.NET Core solution (`DevPath.Core`, `DevPath.Infrastructure`, `DevPath.Api`, `DevPath.Tests`) rather than microservices or heavy CQRS/MediatR abstractions.
- **Rationale**: DevPath is a long-term personal platform. A modular monolith delivers clean boundaries, straightforward debugging, atomic PostgreSQL transactions, and low operational overhead without unnecessary ceremony.

## ADR-002: 100% Data-Driven Curriculum & Extensibility
- **Decision**: Model Learning Paths, Courses, Categories, Technologies, Modules, Topics, Lessons, structured Lesson Sections, Resources, Coding Exercises, and Assessments as relational database records with zero language- or course-specific tables.
- **Rationale**: Allows introducing Python, JavaScript, Go, Rust, Docker, Kubernetes, System Design, or AI/ML at any time through the UI/API without database migrations or code changes.

## ADR-003: Externalized Editable Seed Content Packs
- **Decision**: Author the initial **C# and .NET Backend Engineering** curriculum and interactive teaching lessons in external JSON files under `content/seed/`, imported once per new account via `CurriculumSeedService`.
- **Rationale**: Separates educational content from business logic and guarantees all seeded curriculum items are editable or removable just like user-created content.

## ADR-004: Evidence-Based Mastery with Separate Manual Override Audit Trail
- **Decision**: Compute `TopicCompetency.Stage` via pure domain logic (`MasteryEvaluator`) from actual records (lesson completions, passed practical exercises, passing assessment scores, independent implementation, and teach-back word count). Store manual overrides in dedicated `ManualOverride*` columns.
- **Rationale**: Prevents checkbox-driven false mastery while preserving escape-hatch flexibility without polluting verified competency metrics.

## ADR-005: No Server-Side Arbitrary Code Execution
- **Decision**: Do not compile or execute untrusted user-submitted code on the API server. Support hands-on practical competence via interactive code-output prediction, code-correction/debugging assessments, local IDE coding challenges with acceptance criteria, GitHub repository/commit submissions, and manual evaluation.
- **Rationale**: Eliminates remote code execution (RCE) risks and container-sandbox infrastructure complexity while still verifying genuine implementation ability.

## ADR-006: Lightweight Vanilla HTML/CSS/JS Frontend
- **Decision**: Build the frontend using semantic HTML5, CSS custom properties (light/dark themes, responsive layout), and native ES Modules (`wwwroot/js/`) served directly by ASP.NET Core without npm/bundler/framework lock-in.
- **Rationale**: Zero build-tool churn, fast page loads, strict XSS escaping/sanitization, and clean REST API separation.
