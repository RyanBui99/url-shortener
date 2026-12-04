# Spec: URL Shortener

## Assumptions
1. Codes are case-sensitive: `/My-Link` and `/my-link` are two different links. Codes are stored exactly as entered. Generated codes use only lowercase letters and digits. Reserved words are matched in any case, because ASP.NET Core routes ignore case.
2. A long URL can be shortened more than once. Each time creates a new link. For example, `https://google.se` can have `/search`, `/g`, and a generated code, and all of them work.
3. Only http and https URLs are accepted. URLs to this app's own host are rejected, to prevent redirect loops. Spaces around a URL are removed before validation.
4. A custom code that is already taken is rejected. The user chooses another code.
5. Spaces around a custom code are removed. An empty custom code means "generate a code".

## Acceptance criteria
Each AC id is `AC-S<story>-<number>`. Build the stories in order. In each story, build the backend criteria first, then the frontend criteria.
Backend criteria are integration tests. Each test class uses its own temporary SQLite file.
Frontend criteria are component tests. Manual checks are marked.

### Story 1: A user can create a short URL
- AC-S1-1: `POST /api/links` with a valid URL returns `201` with an 8-character lowercase base36 code and the full short URL. The `Location` header is the short URL.
- AC-S1-2: If a generated code is already in use, the service tries a new code and returns `201`. After 5 failed attempts it returns `500` as ProblemDetails.
- AC-S1-3: A second create for the same URL returns `201` with a new code. Both links work.
- AC-S1-4: An invalid URL (empty, not http/https, longer than 2048 characters, or the host of the configured public base URL) returns `400` with an error on `url`. A missing or malformed JSON body returns `400` as ProblemDetails.
- AC-S1-5: An unexpected exception returns `500` as ProblemDetails, with no stack trace and no exception message.
- AC-S1-6 (frontend): After a successful create, the form shows the short URL. The submit button is disabled while a create runs.
- AC-S1-7 (frontend): A server error on `url` appears under the URL input. A network error or a `500` shows one message on the form, and the inputs keep their values.

### Story 2: A user can follow a short URL
- AC-S2-1: `GET /{code}` for a known code returns `302` with `Location` set to the long URL.
- AC-S2-2: `GET /{code}` for an unknown code returns `404` with a simple HTML page for a human.

### Story 3: A user can see the history, also after a restart
- AC-S3-1: `GET /api/links` returns all links, newest first.
- AC-S3-2 (manual): Links and history are still there after the API restarts. The SQLite file is outside the build folder and ignored by git.
- AC-S3-3 (frontend): The history list shows loading, empty, and error states.
- AC-S3-4 (frontend): After a create, the new link appears at the top of the history.
- AC-S3-5 (frontend): When the entered URL (after trimming) exactly matches the URL of a link in the history, the form shows a hint that names the existing short links. The hint never blocks the create.

### Story 4: A user can choose a custom code
- AC-S4-1: `POST /api/links` with a valid custom code returns `201` with that code exactly as entered. This also works for a URL that already has a link.
- AC-S4-2: `/My-Link` and `/my-link` can be created as two links, and each redirects to its own URL.
- AC-S4-3: A custom code that is already taken returns `409` as ProblemDetails, with an error on `customCode`.
- AC-S4-4: Concurrent requests for the same custom code create exactly one link. All other requests get `409`.
- AC-S4-5: A custom code that breaks the pattern `^[A-Za-z0-9_-]{3,32}$` or is a reserved word in any case (`api`, `assets`, so also `API`) returns `400` with an error on `customCode`.
- AC-S4-6 (frontend): The form has an optional custom code input. A server error on `customCode` appears under it.

## Data
- One `Links` table: `Id`, `Code`, `Url`, `CreatedAt`.
- Unique index on `Code`. The database, not the code, guarantees that a code is used once. SQLite compares text case-sensitively by default (`BINARY` collation), so the index matches assumption 1.
- `CreatedAt` is a UTC `DateTime`, because the EF Core SQLite provider cannot sort by `DateTimeOffset`.
- History order: `CreatedAt` descending, then `Id` descending.

## API contract
- Create request: `{ "url": string, "customCode"?: string }`.
- Link response (create and each history item): `{ "code", "shortUrl", "url", "createdAt" }`. `createdAt` is ISO 8601 in UTC.
