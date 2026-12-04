---
name: commit-by-area
description: Commit finished work in this repository as one commit per area (backend, migrations, frontend, tooling), never one mixed commit. Use only when the user asks to commit, for example "commit story 2", "commit the changes", or "make the commits". Do not use it to decide whether to commit; CLAUDE.md says the user decides.
---

# Commit by area

The user reviews history area by area. Each commit holds the changes of exactly one area.
If the work touched three areas, make three commits. If it touched one, make one.

## Areas

Sort every changed file (modified, added, deleted, and untracked) by its path. The first matching row wins.

| Order | Area | Paths | Commit type |
|---|---|---|---|
| 1 | Backend | `backend/` except migrations. Includes `backend/UrlShortener.Api.Tests/`, `appsettings*.json`, `Program.cs`, and the EF Core model in `Data/*.cs`. | `feat`, `fix`, `test`, or `refactor` |
| 2 | Migrations | `backend/UrlShortener.Api/Data/Migrations/` (the migration, its `.Designer.cs`, and `LinksDbContextModelSnapshot.cs`) | `feat(db)` or `fix(db)` |
| 3 | Frontend | `frontend/` | `feat`, `fix`, `test`, or `refactor` |
| 4 | Tooling | Everything else: `.claude/`, `scripts/`, root config | `chore` |

Rules for the sort:
- The EF Core entity and `DbContext` belong to Backend. Only the generated files under `Data/Migrations/` belong to Migrations.
- Docs (`README.md`, `docs/`) go with the area the doc describes. If the doc covers several areas, put it in Tooling as `docs:`. Never edit `docs/spec.md` to make a commit fit.
- Commit in the order of the table. A migration references the `DbContext` type, so Backend must come first or the Migrations commit does not build.
- Skip an area that has no changes. Do not make an empty commit.

## Never commit

- `.claude/settings.local.json`, `*.db`, `*.db-shm`, `*.db-wal`, `bin/`, `obj/`, `node_modules/`, `dist/`. Git ignores them; if one shows in `git status`, stop and tell the user.
- A file with a secret (a key, token, password, or real connection string to a server). Stop and tell the user.
- Work that is not finished. If `git status` shows files from a later story, ask which files belong to this commit set.

## Steps

1. **Check the branch.** Run `git branch --show-current`. If it is `main`, create a branch first (`git switch -c <type>/<short-topic>`, for example `feat/story-2-redirect`). Never push.
2. **List the changes**, including untracked files one by one:
   ```bash
   git status --short --untracked-files=all
   ```
3. **Sort the files** into the areas above. Show the user the table of area to files before you stage anything, unless the user already approved the split in this conversation.
4. **Run the gate once** on the full working tree. `./scripts/check.sh` must print `CHECK PASSED`. If it fails, stop. Do not commit broken work.
5. **Commit each area in order.** For each area:
   ```bash
   git add -- <exact paths of this area>
   git diff --cached --name-only   # must list only this area's files
   git commit -F <message file>
   ```
   - Stage by explicit path. Never use `git add -A`, `git add .`, or `git commit -a`.
   - If the staged list has a file from another area, run `git restore --staged -- <file>` and stage again.
   - Never use `--no-verify` or `--amend` on a commit that already existed before this task.
6. **Verify.** Run `git status --short` (must be empty, or show only files the user chose to leave out) and `git log --oneline -<number of commits>`.

## Message format

Match the existing history: a Conventional Commit subject, a blank line, then short bullets in plain English.

```
feat: create short links with POST /api/links

- LinkService validates the URL, generates an 8-character code, and retries on a unique-index conflict.
- Errors are ProblemDetails with no exception text.
- Integration tests: CreateLinkTests, ShortCodeTests.
```

- Subject: imperative, lowercase after the type, no period, at most 72 characters.
- Name the story or acceptance criteria in the body when it helps (`Story 1: AC-S1-1 to AC-S1-5`).
- Say in the body when a commit depends on the next one, for example: "The tests pass after the CreateLinks migration commit."
- No em dashes.

## Report

End with the list of commits (`git log --oneline`), the branch name, the gate output line `CHECK PASSED`, and any file you left uncommitted and why.
