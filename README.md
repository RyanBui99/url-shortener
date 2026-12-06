# URL Shortener

A small web application that turns a long URL into a short link that redirects to the original.
ASP.NET Core (.NET 10), EF Core and SQLite. React, TypeScript and Vite.

## Running locally

You need the .NET 10 SDK or newer, and Node 20.19+ or 22.12+.

Build the React app into the API, then start the API:

```bash
npm --prefix frontend ci
npm --prefix frontend run build
dotnet run --project backend/UrlShortener.Api
```

Open http://localhost:5185. The API serves the app, the JSON API under `/api`, and the short links. At startup it creates the SQLite file `backend/UrlShortener.Api/urlshortener.db` and applies the migrations.

For frontend work with hot reload, keep the API running and start Vite in a second terminal:

```bash
npm --prefix frontend run dev
```

Open http://localhost:5173. Vite sends `/api` requests to the API. Short links still use http://localhost:5185.

Run every check (backend format and tests, frontend typecheck, lint, tests and build). It ends with `CHECK PASSED`:

```bash
./scripts/check.sh
```

## How I verified it

`./scripts/check.sh` is the definition of done. Each acceptance criterion in [`docs/spec.md`](docs/spec.md) has a test, except AC-S3-2, which is a manual check.

**Backend: 67 integration tests.** They send real HTTP requests through `WebApplicationFactory`. Each test class uses its own temporary SQLite file, not an in-memory database, so concurrent requests use separate connections.

| Test class | What it covers |
|---|---|
| `CreateLinkTests` | Generated codes, a retry after a collision, `500` after 5 collisions, custom codes, `409` for a taken code, 10 concurrent requests for one code (exactly one succeeds), URL and code rules, links to this app's own host, malformed JSON, and a `500` with no exception details |
| `RedirectTests` | `302` with the long URL, a non-ASCII URL, the `404` page, and case-sensitive codes |
| `LinkHistoryTests` | Newest first, UTC timestamps, and a stable order for equal timestamps |
| `ShortCodeTests` | The length and the alphabet of generated codes |
| `SpaHostingTests` | The API serves the React app, and a file such as `/favicon.svg` is served instead of a short code lookup |

**Frontend: 18 component tests** (Vitest and React Testing Library). They cover the short link after a create, the disabled button during a create, field errors under the correct input, one message for a network error, a `500` or a proxy error page, and the history states: loading, empty, error, and a new link at the top.

**Manual checks** in the browser:
- Create a link, follow it, and get a `302` to the long URL.
- Open an unknown code. The `404` page appears, and its link goes back to the app.
- Enter a URL without `https://`, then a taken custom code. Each error appears under its input.
- Stop the API and submit. The form and the history show their error messages.
- Restart the API. The history is still there (AC-S3-2).

## Scope

The brief's requirements: create a short URL in a UI, redirect to the original URL, see the history after a restart, and choose a custom short code. Acceptance criteria for each: [`docs/spec.md`](docs/spec.md).

Out of scope: authentication and multiple users, editing or deleting links, expiry, click analytics, rate limiting, malicious URL checks, pagination, hosting.

## Assumptions

**Functional**
1. Codes are case-sensitive: `/My-Link` and `/my-link` are two different links.
2. A long URL can be shortened more than once. Each time is a new link in the history.
3. Only `http` and `https` URLs are accepted. Links to this app's own host are rejected, to prevent redirect loops.
4. A custom code that is already in use is rejected, never silently changed.

**Non-functional**
- **One user, running locally.** No auth, and no personal data is stored.
- **Read-heavy.** A link is created once and followed many times, so the redirect is the path to keep fast.
- **Small volume.** Thousands of links. One API instance and one database are enough.
- **Correct under concurrency.** A code never belongs to two links.
- **Durable.** Links survive a restart (a SQLite file on disk).
- **Easy to run.** A reviewer needs only the .NET SDK and Node. No Docker.

## Architecture

```mermaid
flowchart LR
  Browser -->|"GET / (React app)"| Api
  Browser -->|"POST, GET /api/links"| Api
  Browser -->|"GET /{code}"| Api
  subgraph Api["ASP.NET Core API"]
    Endpoints["Endpoints (thin)"] --> LinkService
  end
  LinkService -->|EF Core| Db[(SQLite)]
```

One origin serves the React app, the JSON API under `/api`, and redirects at `/{code}`. One `Links` table, with a unique index on `Code`.

## Decisions

| Decision | Choice | Why |
|---|---|---|
| Short code | 8 random lowercase letters and digits | About 2.8 trillion codes, and not guessable. Lowercase only, so a code is easy to read and type. |
| Uniqueness | The unique index enforces it, not a check before insert | A test sends 10 concurrent requests for one custom code and expects exactly one success. |
| Redirect | `302`, not `301` | Browsers do not cache a `302`, so every click reaches the server. That gives more control: links can later be changed, disabled or counted. |
| API style | REST, not GraphQL | Small surface, and a redirect is plain HTTP anyway. |
| Storage | SQLite + EF Core | Fits one user and one instance, and runs with no setup. The unique index enforces correctness, and EF Core keeps the provider replaceable. |
| Errors | `ProblemDetails` everywhere | One error shape. The UI shows each field error under its input. |

## Where it will break first

**When it goes public**
- **Abuse of the create endpoint:** spam and malicious links. Direction: rate limiting, URL checks, auth.

**When traffic grows**
- **Redirect reads:** one database round trip per redirect. Direction: caching.
- **Concurrent writers:** SQLite allows one writer at a time. With several API instances, the database must be a server. Direction: change the EF Core provider to PostgreSQL. The uniqueness design stays the same.

## Known limitations

- Single user, no authentication.
- The history shows every link to anyone who can reach the app. If you expose it, for example in production or through a tunnel such as ngrok, anyone can see every link and create new ones.
- No pagination on the history list.
- No rate limiting or malicious URL check.
- Links cannot be edited or deleted.

## What I would build next

1. **Authentication.** Each link gets an owner, so each user sees only their own history and can edit or disable their links. The redirect stays public: only creating and managing links needs a sign-in. This comes first, because analytics needs an owner to show the numbers to.
2. **Click analytics.** The redirect publishes a click event and returns at once, and a worker turns the events into counts per link. The redirect stays fast, and the counts are a few seconds behind. This is also why redirects are `302`: every click reaches the server.

## How I used AI

I used Claude Code as a coding agent, from the spec to the commit:

1. **Spec first.** Before any code, I went through the open questions with the agent, for example whether a taken custom code is rejected or overwritten. I wrote the answers into [`docs/spec.md`](docs/spec.md) as one user story per requirement, with acceptance criteria under each (`AC-S1-1`).
2. **Rules.** [`CLAUDE.md`](CLAUDE.md) holds the rules the agent must follow: thin endpoints, uniqueness from the index (insert, then handle the conflict), ProblemDetails for every error, and no new packages without asking. The spec and the rules are in the first commit, before any feature code.
3. **One acceptance criterion at a time.** The agent proposed a plan for each step, and I approved it before it wrote code.
4. **Tests first for the backend.** The agent wrote a failing test, ran it to see it fail, and then wrote the code.
5. **One gate.** `./scripts/check.sh` defines "done" for the agent and for me.
6. **Browser checks.** The agent checked the stories against their acceptance criteria in Chrome, and I tested the app by hand.
7. **Reviews.** I ran code reviews and a security review on the story diffs, and applied only the findings that did not add complexity. At the end, I reviewed the whole project against the spec and the assumptions.
8. **Commits.** I read every diff. The agent commits only when I tell it to, with a skill ([`commit-by-area`](.claude/skills/commit-by-area)) that makes one commit per area: backend, migrations, frontend, tooling.
