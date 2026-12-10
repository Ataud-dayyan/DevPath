# DevPath — Personal Software Engineering Learning & Competency Platform

DevPath is a lightweight, data-driven learning, teaching, and competency-tracking platform built with **C# / ASP.NET Core (.NET 10)**, **Entity Framework Core + PostgreSQL**, and **Vanilla HTML/CSS/JavaScript**.

Its core principle: **demonstrated competency — not watched lessons or checkboxes — is the measure of mastery.**

## Architecture Overview

- `src/DevPath.Core`: Domain entities, enums, DTOs, and pure domain logic (`MasteryEvaluator`, `RevisionScheduler`).
- `src/DevPath.Infrastructure`: EF Core `DevPathDbContext`, PostgreSQL migrations (`Migrations/`), PBKDF2 password hashing, `CompetencyService`, `AdaptiveRecommendationService`, and JSON-driven `CurriculumSeedService`.
- `src/DevPath.Api`: RESTful ASP.NET Core Web API (`/api/v1/*`), JWT Bearer authentication, RFC 7807 `ProblemDetails` error handling, Swagger/OpenAPI (`/swagger`), and the responsive Vanilla HTML/CSS/JS SPA (`wwwroot/`).
- `content/seed/`: Editable, external JSON curriculum and teaching packs (`learning-path-csharp-backend.json`, `rich-lessons-course1.json`, `rich-lessons-backend.json`) — completely decoupled from business logic.
- `tests/DevPath.Tests`: xUnit unit tests and full HTTP integration tests (`WebApplicationFactory<Program>`).

## Prerequisites

- .NET 10 SDK (verified with `10.0.204`)
- PostgreSQL 17 (running locally on port `5432`)

## First-Time Local Setup (No Secrets in Git)

1. **Create the PostgreSQL database** (using `psql` or pgAdmin):
   ```sql
   CREATE DATABASE devpath_dev;
   ```

2. **Configure secrets safely via `dotnet user-secrets`**:
   ```powershell
   dotnet user-secrets set --project src/DevPath.Api "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=YOUR_PG_PASSWORD"
   dotnet user-secrets set --project src/DevPath.Api "Jwt:SigningKey" "REPLACE_WITH_A_STRONG_RANDOM_SECRET_AT_LEAST_32_CHARS"
   ```

3. **Apply EF Core PostgreSQL migrations**:
   ```powershell
   $env:DEVPATH_DB_CONNECTION="Host=localhost;Port=5432;Database=devpath_dev;Username=postgres;Password=YOUR_PG_PASSWORD"
   dotnet dotnet-ef database update --project src/DevPath.Infrastructure --startup-project src/DevPath.Infrastructure
   ```

4. **Run the application**:
   ```powershell
   dotnet run --project src/DevPath.Api
   ```
   Open the URL shown in the console (e.g., `http://localhost:5000` or `https://localhost:5001`), register your personal account, and your editable **C# and .NET Backend Engineering** starter curriculum will initialize automatically. Swagger UI is available at `/swagger`.

## Deploying to Render (Access from Any Device)

DevPath ships with a production multi-stage [Dockerfile](Dockerfile) and a [render.yaml](render.yaml) Blueprint that automatically provisions both the ASP.NET Core Docker Web Service and a managed PostgreSQL database:

1. Push this repository to GitHub (public or private).
2. In the [Render Dashboard](https://dashboard.render.com/), click **New + -> Blueprint** and select your GitHub repository.
3. Render reads `render.yaml` and automatically:
   - Creates the `devpath-db` PostgreSQL database and links `DATABASE_URL`
   - Generates a secure random `JWT_SIGNING_KEY`
   - Builds the `.NET 10` multi-stage Docker image
   - Runs EF Core migrations automatically on boot (`AUTO_MIGRATE=true`)
   - Verifies readiness via `/api/v1/health`
4. Open your `https://<your-service>.onrender.com` URL on desktop, tablet, or phone and create your account.

## Running Tests

```powershell
dotnet test
```

To run integration tests directly against a dedicated PostgreSQL test database:
```powershell
$env:DEVPATH_TEST_CONNECTION="Host=localhost;Port=5432;Database=devpath_test;Username=postgres;Password=YOUR_PG_PASSWORD"
dotnet test
```

## Key Architectural Decisions

1. **Modular Monolith over Microservices**: Clean 3-project separation keeps development, debugging, migrations, and deployment straightforward for a long-term personal platform.
2. **100% Data-Driven Extensibility**: Zero language- or course-specific database tables. Adding Python, Go, Rust, Docker, Kubernetes, or AI/ML requires zero code or schema changes.
3. **Evidence-Based Mastery**: Completing lessons never awards `Mastered`. Topics require configured evidence (learning completion, practical exercise, passing assessment, independent implementation, and teach-back explanation). Manual overrides are audited separately from verified mastery.
4. **Honest Assessment Grading**: Objective questions auto-grade; subjective and code responses stay `PendingReview` until manually evaluated against revealed reference answers. Answer keys are never returned before submission.
5. **No Server-Side RCE**: Arbitrary user code is never executed on the server; hands-on mastery uses interactive code-output prediction, code-correction/debugging tasks, local IDE builds with acceptance criteria, and GitHub commit tracking.
