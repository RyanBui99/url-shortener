# URL Shortener

ASP.NET Core Minimal APIs (.NET 10), EF Core, SQLite. React, TypeScript, Vite.
Spec and acceptance criteria: `docs/spec.md`. Assumptions and decisions: `README.md`. The code must match both.

## Workflow

- Done = `./scripts/check.sh` prints `CHECK PASSED`. Quote its output.
- Build one acceptance criterion at a time. Propose a plan and wait for approval.
- Backend criteria: write the failing test first, see it fail, then write the code.
- Never edit `docs/spec.md` or weaken a test to make it pass. Ask first.
- No new NuGet or npm package without asking first. Verify versions and APIs against live docs.
- Do not commit. The user reviews every diff and commits.

## Backend rules

- Endpoints stay thin: parse the request, call one `LinkService` method, map the outcome to `TypedResults`.
- Expected outcomes (created, conflict, invalid) are a result type, not exceptions.
- Uniqueness comes from the unique index on `Code`. Insert, then handle the conflict. Never check before insert.
- Every error response is ProblemDetails. No stack traces or exception messages in responses.
- Codes are case-sensitive. Generated codes are lowercase. Reserved words are matched in any case.

## SQLite details

- Unique violation: `DbUpdateException` with an inner `SqliteException`, `SqliteErrorCode` 19, `SqliteExtendedErrorCode` 2067. Detach the failed entity before a retry.
- `CreatedAt` is a UTC `DateTime`. The EF Core SQLite provider cannot sort by `DateTimeOffset`.
- Integration tests use a temporary SQLite file for each test class, never `:memory:`. An in-memory database needs one shared connection, which serializes requests and hides the race in the concurrency test.
- The database file lives outside `bin/` and is ignored by git.

## Layout

- `backend/UrlShortener.Api/`: `Endpoints/`, `Services/`, `Data/`, `Program.cs`. No `Helpers` or `Utils`.
- `backend/UrlShortener.Api.Tests/`: one test class per area (`CreateLinkTests`, `RedirectTests`, `LinkHistoryTests`, `ShortCodeTests`).
- `frontend/src/`: `api/` (typed client, ProblemDetails parser), `hooks/`, `components/`. Components never call `fetch`.
- One origin: the API serves `/api/links`, the SPA build, and `/{code}`. In development, Vite proxies `/api` to the backend.
