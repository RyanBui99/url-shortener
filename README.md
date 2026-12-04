# URL Shortener

A small web application that turns a long URL into a short link that redirects to the original.
ASP.NET Core (.NET 10), EF Core and SQLite. React, TypeScript and Vite.

## Running locally

_Written when the application is built._

## How I verified it

_Written when the application is built._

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
| Redirect | `302`, not `301` | Links stay changeable and countable. |
| API style | REST, not GraphQL | Small surface, and a redirect is plain HTTP anyway. |
| Storage | SQLite + EF Core | Fits one user and one instance, and runs with no setup. The unique index enforces correctness, and EF Core keeps the provider replaceable. |
| Errors | `ProblemDetails` everywhere | One error shape. The UI shows each field error under its input. |

## Where it will break first

**When it goes public**
- **Abuse of the create endpoint:** spam and malicious links. Direction: rate limiting, URL checks, auth.
- **Personal data:** auth adds emails, analytics adds IP addresses. Direction: collect less, set retention, support erasure.

**When traffic grows**
- **Redirect reads:** one database round trip per redirect. Direction: caching. A CDN conflicts with click counting.
- **Click analytics:** a write on every read. Direction: asynchronous events, off the redirect path.
- **Concurrent writers:** SQLite allows one writer at a time. With several API instances, the database must be a server. Direction: change the EF Core provider to PostgreSQL. The uniqueness design stays the same.
- **History with many users:** the redirect stays one unique-index lookup. The history list is the part that grows. Direction: an index per user and pagination.

## Known limitations

- Single user, no authentication.
- No pagination on the history list.
- No rate limiting or malicious URL check.
- Links cannot be edited or deleted.

## How I used AI

_Written when the application is built._
