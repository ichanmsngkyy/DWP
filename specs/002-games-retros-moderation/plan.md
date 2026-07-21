# Implementation Plan: Games, Retrospectives, and Admin Moderation

**Branch**: Not created (no `before_specify` hook configured) | **Date**: 2026-07-21 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-games-retros-moderation/spec.md`

## Summary

Add a backend-only catalog and authoring slice to the preserved .NET scaffold. Admins manage and
archive games; Authors create, edit, and publish retrospectives; Admins moderate retrospectives and
deactivate users without deleting history. ASP.NET Core controllers delegate to focused asynchronous
services, EF Core stores the domain beside Identity in SQL Server LocalDB, SQL Server `rowversion`
tokens prevent lost updates, and each state-changing operation writes its audit data consistently.
Comments, frontend work, physical deletion, user reactivation, and image storage are excluded.

## Technical Context

**Language/Version**: C# 12 on .NET 8

**Primary Dependencies**: ASP.NET Core controllers, ASP.NET Core Identity, Entity Framework Core 8 SQL
Server provider, Swashbuckle/OpenAPI, existing cookie authentication and antiforgery middleware

**Storage**: SQL Server LocalDB `ProjectModels` through the existing `ApplicationDbContext`; EF Core
migrations for Games, Retrospectives, immutable ModerationRecords, and expanded security audit events

**Testing**: xUnit, `WebApplicationFactory<Program>`, and isolated SQL Server LocalDB databases with
real migrations; focused service unit tests only where a state rule can be tested without duplicating
integration coverage

**Target Platform**: Windows development machines with .NET 8 and SQL Server Express LocalDB; ASP.NET
Core HTTPS host backed by a SQL Server-compatible database for deployment

**Project Type**: Backend-only ASP.NET Core controller API in the existing web-service project

**Performance Goals**: Normal catalog reads and writes complete within 500 ms at p95 in warmed local
acceptance tests; 50 concurrent update attempts finish without duplicate effective transitions or
silent lost updates

**Constraints**: Cookie authentication; `X-XSRF-TOKEN` on every unsafe method; server-side Admin,
Author, and owner checks; no hard deletion; 10-500 character moderation/deactivation reasons; UTC
timestamps; base64 row versions; domain mutation and successful audit writes commit atomically; no
frontend or comments

**Scale/Scope**: College-project scale, initially up to 1,000 users, 10,000 games, 100,000
retrospectives, and 50 concurrent callers; four domain states, game archival, retrospective moderation,
and one-way user deactivation only

## Constitution Check

*GATE: Passed before Phase 0 research and re-checked after Phase 1 design.*

- **Vertical Slice - PASS**: The five prioritized backend journeys each include API, focused service,
  persistence, audit, contract, and LocalDB test coverage. No UI is required by this feature's explicit
  backend-only scope, and comments are not introduced.
- **Ownership and Lifecycle - PASS**: Game archival preserves relationships. Retrospective ownership is
  derived from the authenticated user, all valid Draft/Published/Unpublished/Removed transitions are
  explicit, and moderation/deactivation require retained reasons.
- **Security - PASS**: Cookie authentication, antiforgery, role policies, resource ownership checks,
  non-disclosing private-record responses, request validation, immutable moderation records, and
  security-stamp invalidation are designed at server boundaries.
- **Critical Tests - PASS**: LocalDB integration tests cover roles, ownership, visibility,
  relationships, every lifecycle transition, reason validation, rowversion conflicts, idempotence,
  audit consistency, antiforgery, and deactivation. No React states are affected.
- **Simplicity and Traceability - PASS**: Existing projects and one DbContext are retained. Thin
  controllers call focused game, retrospective, moderation, and user-administration services using
  async I/O; no generic repository or new application layer is planned.
- **Accessibility - PASS (not applicable to UI)**: There is no user-facing interface change. Stable
  success and Problem Details outcomes are specified so a later accessible client can distinguish
  validation, authentication, authorization, absence, conflict, and moderation states.

**Post-design re-check**: PASS. `research.md` resolves all technology and behavior choices;
`data-model.md` specifies ownership, constraints, deletion behavior, transactions, and transitions;
`contracts/openapi.yaml` enforces cookie/antiforgery boundaries and concurrency tokens; and
`quickstart.md` validates the complete backend slice against LocalDB. No constitutional exception or
unjustified abstraction was introduced.

## Project Structure

### Documentation (this feature)

```text
specs/002-games-retros-moderation/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   `-- openapi.yaml
`-- tasks.md                  # Created later by /speckit.tasks; not part of this phase
```

### Source Code (repository root)

```text
dotnet-backend/
|-- dotnet-backend/
|   |-- Contracts/
|   |   |-- Games/
|   |   |-- Retrospectives/
|   |   `-- Admin/
|   |-- Controllers/
|   |-- Data/
|   |   `-- Migrations/
|   |-- Models/
|   |-- Services/
|   |   |-- Games/
|   |   |-- Retrospectives/
|   |   `-- Admin/
|   |-- dotnet-backend.csproj
|   |-- dotnet-backend.slnx
|   `-- Program.cs
`-- dotnet-backend.Tests/
    |-- Integration/
    |   |-- Games/
    |   |-- Retrospectives/
    |   `-- Moderation/
    |-- Unit/
    `-- GameRetrospective.Api.Tests.csproj
```

**Structure Decision**: Preserve the original `dotnet-backend/dotnet-backend` API scaffold and its
existing `dotnet-backend/dotnet-backend.Tests` project exactly where they are. Group additions by
feature inside those projects, reuse the existing Identity/EF Core/security infrastructure, and make
no changes under `react-frontend`.

## Delivery Sequence

1. Extend the shared model and migration with Game, Retrospective, ModerationRecord, user deactivation,
   relationships, indexes, check constraints, and concurrency tokens.
2. Deliver Admin game create/update/archive plus public active-game reads and transactional auditing.
3. Deliver owner-derived retrospective creation, private owner/Admin reads, editing, and public reads.
4. Deliver owner publication and Admin unpublish/remove/restore transitions with concurrency checks and
   immutable moderation history.
5. Deliver idempotent Admin user deactivation, security-stamp invalidation, and retained authorship.
6. Run focused and complete LocalDB integration suites, lint the OpenAPI contract, and reconcile docs.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| None | N/A | N/A |
