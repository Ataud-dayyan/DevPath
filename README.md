# DAYRO Academy — Powered by DevPath

**DAYRO Academy** (part of the **DAYRO** ecosystem, powered by **DevPath**) is a lightweight, data-driven software engineering learning, teaching, and competency-tracking platform built with **C# / ASP.NET Core (.NET 10)**, **Entity Framework Core + PostgreSQL**, and **Vanilla HTML/CSS/JavaScript**.

Its core principle: **demonstrated competency — not watched lessons or checkboxes — is the measure of mastery.**

## Architecture Overview

- `src/DevPath.Core`: Domain entities, enums, DTOs, and pure domain logic (`MasteryEvaluator`, `RevisionScheduler`, `InteractivePayloadSanitizer`, `ConnectionStringHelper`).
- `src/DevPath.Infrastructure`: EF Core `DevPathDbContext`, PostgreSQL migrations (`Migrations/`), PBKDF2 password hashing, `CompetencyService`, `AdaptiveRecommendationService`, and JSON-driven `CurriculumSeedService`.
- `src/DevPath.Api`: RESTful ASP.NET Core Web API (`/api/v1/*`), JWT Bearer authentication, RFC 7807 `ProblemDetails` error handling, Swagger/OpenAPI (`/swagger`), and the responsive Vanilla HTML/CSS/JS SPA (`wwwroot/`) with 5 themes.
- `content/seed/`: Editable, external JSON curriculum and teaching packs (`learning-path-csharp-backend.json` + `stage-1-foundations.json` through `stage-6-production.json`) decoupled from application logic.
- `tests/DevPath.Tests`: xUnit unit tests and full HTTP integration tests (`WebApplicationFactory<Program>`), supporting both in-memory SQLite and real PostgreSQL.

## Prerequisites

- **.NET 10 SDK** (verified with `10.0.204`)
- **PostgreSQL 17** (local or managed cloud PostgreSQL such as Neon / Render)

## Local Development Setup (No Secrets in Git)

1. **Restore local .NET CLI tools** (installs the exact `dotnet-ef` version pinned in `dotnet-tools.json`):
   ```powershell
   dotnet tool restore
   ```

2. **Create a local PostgreSQL database** (using `psql` or pgAdmin):
   ```powershell
   & "C:\Program Files\PostgreSQL\17\bin\psql.exe" -h localhost -U postgres -c "CREATE DATABASE devpath_dev;"
   ```

3. **Store your connection string and JWT signing key safely via `dotnet user-secrets`**:
   ```powershell
   dotnet user-secrets set --project src/DevPath.Api "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=YOUR_PG_PASSWORD"
   dotnet user-secrets set --project src/DevPath.Api "Jwt:SigningKey" "REPLACE_WITH_A_STRONG_RANDOM_SECRET_AT_LEAST_32_CHARS"
   ```

4. **Apply EF Core PostgreSQL migrations**:
   ```powershell
   $env:DEVPATH_DB_CONNECTION="Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=YOUR_PG_PASSWORD"
   dotnet tool run dotnet-ef database update --project src/DevPath.Infrastructure --startup-project src/DevPath.Infrastructure
   ```

   To add a new migration after changing entities:
   ```powershell
   dotnet tool run dotnet-ef migrations add <MigrationName> --project src/DevPath.Infrastructure --startup-project src/DevPath.Infrastructure --output-dir Migrations
   ```

5. **Run the application**:
   ```powershell
   dotnet run --project src/DevPath.Api
   ```
   Open `http://localhost:5016` (or `https://localhost:7182`), register your personal account, and your editable **C# and .NET Backend Engineering** curriculum will initialize automatically. Swagger UI is available at `/swagger`.

## Deploying to Render (with Render Postgres or Neon)

DAYRO Academy ships with a multi-stage [Dockerfile](Dockerfile) and [render.yaml](render.yaml):

1. Push this repository to GitHub (`main` branch).
2. Connect the repository on Render (Docker runtime).
3. Configure environment variables:
   - `ASPNETCORE_ENVIRONMENT=Production`
   - `AUTO_MIGRATE=true` (automatically applies EF Core migrations on startup)
   - `JWT_SIGNING_KEY` (32+ random characters)
   - `DATABASE_URL` (standard `postgresql://...` URI from Render Postgres or Neon — automatically normalized by `ConnectionStringHelper`)
   - **Passwordless Email Verification (Required in Production)** — choose either **Brevo** (recommended if you don't own a custom domain yet; free 300 emails/day with a verified Gmail sender) or **Resend**:
     - Option A (**Brevo**):
       - `EMAIL_PROVIDER=Brevo`
       - `BREVO_API_KEY=<your-brevo-api-key>`
       - `EMAIL_FROM=<your-verified-sender-email>`
       - `EMAIL_FROM_NAME=DAYRO Academy`
       - `APP_BASE_URL=https://devpath-3ycf.onrender.com`
     - Option B (**Resend**):
       - `EMAIL_PROVIDER=Resend`
       - `RESEND_API_KEY=<your-resend-api-key>`
       - `EMAIL_FROM=<your-verified-domain-sender>`
       - `EMAIL_FROM_NAME=DAYRO Academy`
       - `APP_BASE_URL=https://devpath-3ycf.onrender.com`
4. **Upgrading an existing Render / Neon deployment (Zero-Data-Loss Migration & Content Sync)**:
   - Schema update: Migration `20261210100225_AddTopicTierAndDiagnosticPlacement` is strictly **additive** — it adds `Topics.Tier` (defaulting existing rows to `1 = Essential`) and `Assessments.IsDiagnosticPlacement` (defaulting to `false`). With `AUTO_MIGRATE=true`, Render applies it automatically on startup without touching existing user accounts or progress.
   - Content sync: After redeploying, existing users can sign in, open **Settings**, and click **Sync New Starter Lessons**. This safely adds the redesigned **6-Stage Mastery Path** (40 fully authored modules + Placement Diagnostic) *alongside* any existing courses and paths, and fills empty seeded modules without modifying or deleting existing progress, custom lessons, or completed assessments.

## Running Unit & Integration Tests

Run the full test suite (default SQLite in-memory backend):
```powershell
dotnet test
```

Run the full test suite directly against a **dedicated local PostgreSQL test database** (never point tests at your production Neon database):
```powershell
& "C:\Program Files\PostgreSQL\17\bin\psql.exe" -h localhost -U postgres -c "CREATE DATABASE devpath_test;"
$env:DEVPATH_TEST_CONNECTION="Host=localhost;Port=5432;Database=devpath_test;Username=postgres;Password=YOUR_PG_PASSWORD"
dotnet test
```

## Key Architectural Decisions

1. **Modular Monolith over Microservices**: Clean 3-project separation keeps development, debugging, migrations, and deployment straightforward.
2. **100% Data-Driven Extensibility**: Zero language- or course-specific database tables. Adding Python, Go, Rust, Docker, Kubernetes, or AI/ML requires zero code or schema changes.
3. **Assessment & Knowledge-Check Integrity**: Correct answers, hints, and explanations are stripped from student-facing lesson and question-bank endpoints. Knowledge checks evaluate server-side (`POST /api/v1/lesson-sections/{id}/check`), returning guided reasoning hints on wrong attempts without immediately giving away the solution; assessment keys are revealed only after attempt submission.
4. **Adaptive Entry & Essential/Applied/Advanced Tiers**: A 10-question cross-stage Placement Diagnostic (`Stages 1–5`) recommends each learner's exact starting stage and lets experienced developers opt into transparent placement credit (`ManualOverrideStage = Proficient`, kept separate from verified mastery). Topics are classified into `Essential`, `Applied`, and optional `Advanced` tiers so beginners can build real backends before specializing.
5. **Evidence-Based Mastery**: Completing lessons never awards `Mastered`. Topics require configured evidence (learning completion, practical exercise, passing assessment, independent implementation, and teach-back explanation). Manual overrides are audited separately.
6. **No Server-Side Arbitrary Code Execution**: Practical competency is verified through interactive code-output prediction, debugging/code-correction assessments, local IDE coding challenges with acceptance criteria, GitHub commit tracking, and manual evaluation.
