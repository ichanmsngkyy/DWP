# Quickstart Validation: Games, Retrospectives, and Admin Moderation

This backend-only guide targets the preserved `dotnet-backend/dotnet-backend` API and
`dotnet-backend/dotnet-backend.Tests` project. No frontend or comment setup is required.

## Prerequisites

- .NET 8 SDK on a supported servicing patch
- SQL Server Express LocalDB with the `ProjectModels` instance
- Node.js/npm only for OpenAPI linting
- Trusted HTTPS development certificate: `dotnet dev-certs https --trust`
- Existing Admin seed configuration supplied through user secrets/environment, never tracked files

See [data-model.md](data-model.md) for persistence rules and
[contracts/openapi.yaml](contracts/openapi.yaml) for request/response details.

## Restore and initialize

From the repository root in PowerShell:

```powershell
sqllocaldb info "ProjectModels"
$env:ConnectionStrings__ApplicationDb = "Server=(localdb)\ProjectModels;Database=GameRetrospectiveDb;Trusted_Connection=True;TrustServerCertificate=True"
dotnet restore "dotnet-backend/dotnet-backend/dotnet-backend.slnx"
dotnet ef database update --project "dotnet-backend/dotnet-backend" --startup-project "dotnet-backend/dotnet-backend"
dotnet run --project "dotnet-backend/dotnet-backend" --launch-profile https
```

Expected result: the API starts on HTTPS, applies the Game/Retrospective/Moderation migration, retains
the existing Identity data, and exposes development Swagger. The database contains rowversion columns
for Game and Retrospective and restrictive historical relationships.

## Run automated validation

```powershell
dotnet test "dotnet-backend/dotnet-backend/dotnet-backend.slnx"
npx --yes @redocly/cli lint "specs/002-games-retros-moderation/contracts/openapi.yaml"
```

Expected result: all xUnit tests pass against isolated `ProjectModels` LocalDB databases and Redocly
reports a valid OpenAPI contract. No React command is part of this feature.

## Manual API setup

Use `GET /api/auth/csrf` before each unsafe request and send the returned `requestToken` as
`X-XSRF-TOKEN` with the paired antiforgery cookie. Sign in through the existing auth API and retain the
`__Host-GameRetro.Auth` cookie. Never place either value in logs or source files.

## Test scenarios

### 1. Game catalog and archival

1. As Admin, create a valid Game and confirm `201`, Active status, base64 `rowVersion`, and one success
   audit event.
2. As Author and anonymous caller, attempt create/update/archive and confirm `403`/`401` with no change.
3. Update the Game with its current rowVersion; then repeat using the stale token and confirm `409`.
4. Create a linked Retrospective, archive the Game, and confirm the Game and relationship remain stored.
5. Confirm the archived Game is absent from the public catalog and rejects a new Retrospective.
6. Repeat archive and confirm it is a no-op without a duplicate effective audit.

### 2. Draft ownership and privacy

1. As Author A, create a Retrospective for an Active Game and confirm AuthorId was session-derived and
   status is Draft.
2. Edit it with the current rowVersion and confirm title/content and UpdatedAtUtc change.
3. As Author B, request and edit Author A's Draft; confirm not-found semantics and no disclosed content.
4. As Admin, confirm the private record is readable for moderation but ownership remains Author A.
5. Attempt creation for archived and missing Games and confirm clear `409` and `404` outcomes.

### 3. Publication and public visibility

1. As Author A, publish the Draft with its current rowVersion and confirm PublishedAtUtc is set.
2. As an anonymous caller, retrieve it and confirm only safe author/game data is returned.
3. Confirm Draft, Unpublished, and Removed records never appear in public list/detail results.
4. As Author B, attempt publication and confirm the private record is not disclosed or changed.
5. Edit the Published retrospective as Author A and confirm it stays Published.

### 4. Retrospective moderation

1. As Admin, unpublish a Published record with a trimmed 10-500 character reason and current
   rowVersion; confirm it becomes Unpublished and disappears publicly.
2. As its Author, attempt publication and confirm `409` until Admin restoration.
3. As Admin, restore it with a reason and current rowVersion; confirm Draft, then let Author republish.
4. Remove Draft, Published, and Unpublished examples; confirm content, Game, Author, and all prior
   ModerationRecords remain.
5. Try every moderation action as Author and with blank/short/oversized reasons; confirm no transition.
6. Race two commands using one rowVersion; confirm one commits and one receives `409`, with exactly one
   effective ModerationRecord/audit pair.

### 5. User deactivation

1. Sign in as an Author in two clients, then deactivate that Author as another Admin using a valid
   reason.
2. Confirm IsActive is false, SecurityStamp changed, and exactly one ModerationRecord and success audit
   exist in the same committed operation.
3. Confirm both old sessions receive `401` on their next protected request and future login fails.
4. Confirm the deactivated user's Published retrospectives remain public and attributed.
5. Repeat deactivation and confirm idempotent success without duplicate effective history.
6. Attempt self-deactivation and non-Admin deactivation; confirm rejection and unchanged user state.

### 6. Transaction, antiforgery, and audit safety

1. Omit or corrupt `X-XSRF-TOKEN` on every unsafe endpoint and confirm `400` before domain changes.
2. Induce a persistence failure while writing a success audit/ModerationRecord and confirm the domain
   mutation is rolled back.
3. Inspect failed authorization/validation/conflict audits and confirm the target state is unchanged.
4. Confirm audit tables contain identifiers, bounded reasons/codes, times, and correlation IDs but no
   retrospective body, password, cookie, token, or request body.
5. Attempt to modify/delete a ModerationRecord through EF test setup and confirm append-only guards
   reject it.

## Completion signal

The phase is implementation-ready when the OpenAPI lint passes and all design decisions are resolved
consistently across the artifacts. The implemented feature is complete only after all LocalDB tests,
the six scenario groups, and the post-design Constitution Check pass.
