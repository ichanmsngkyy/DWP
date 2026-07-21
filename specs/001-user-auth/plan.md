# Implementation Plan: User Registration and Login

**Branch**: `001-user-auth` | **Date**: 2026-07-21 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/001-user-auth/spec.md`

## Summary

Deliver secure author registration, automatic sign-in, login/logout, own-profile access, and password
change as one vertical web slice. Use ASP.NET Core Identity with EF Core SQL Server for credential, role,
lockout, and security-stamp behavior; expose focused controller endpoints backed by an authentication
service; authenticate the browser with a secure HTTP-only cookie and antiforgery tokens. Add React
function-component journeys that call the API through a same-origin development proxy. Validate
authorization, cookie behavior, account throttling, session expiry, accessibility, and audit redaction
with backend integration tests, focused frontend tests, and a small end-to-end suite.

## Technical Context

**Language/Version**: C# 12 on .NET 8; TypeScript 6.0 and React 19.2 on Node.js 24

**Primary Dependencies**: ASP.NET Core Identity, Entity Framework Core 8 SQL Server provider,
Swashbuckle/OpenAPI; React, React DOM, Vite; Vitest, React Testing Library, Playwright

**Storage**: SQL Server LocalDB through EF Core migrations for local Identity, roles, login throttles,
and security audit events; SQL Server-compatible production database; encrypted browser
authentication cookie for the active session

**Testing**: xUnit with `WebApplicationFactory`, isolated SQL Server LocalDB test databases, and
controllable time; Vitest with React Testing Library; Playwright for critical browser/API journeys

**Target Platform**: Modern desktop/mobile browsers; Windows development machines with SQL Server
LocalDB; ASP.NET Core production host with a SQL Server-compatible database and HTTPS; same public
origin for frontend and API

**Project Type**: Full-stack web application with an ASP.NET Core controller API and React SPA

**Performance Goals**: Registration and normal authentication requests complete within 500 ms at
p95 in local acceptance tests, excluding first startup; users reach a protected page within the
15-second product target; 50 concurrent authentication requests complete without data corruption

**Constraints**: Public registration always creates Author; Admin role is seeded or assigned only by
a trusted process; 12-character password policy; five failures in a rolling 15-minute window cause a
15-minute block; 30-minute sliding inactivity timeout; cookie credentials require HTTPS, antiforgery,
and generic login errors; password change invalidates other sessions but refreshes the current one

**Scale/Scope**: College-project scale, initially up to 1,000 users and 50 concurrent users; this slice
contains registration, login/logout, profile read, password change, minimal protected dashboard
landing, and auth-state UI only; recovery, email verification, profile editing, and admin moderation
remain out of scope

## Constitution Check

*GATE: Passed before Phase 0 research and re-checked after Phase 1 design.*

- **Vertical Slice — PASS**: The plan includes persistence, API contracts, React journeys, tests, and
  validation for the smallest usable account slice. The dashboard is only a protected landing page.
- **Ownership and Lifecycle — PASS**: Public registration fixes the Author role; profile/password
  operations derive identity from the authenticated user; session start, expiry, logout, lockout, and
  password-change invalidation are explicit in the data model and contract.
- **Security — PASS**: Identity owns password hashing and verification. Secure HTTP-only cookies,
  antiforgery, same-origin hosting, server authorization, generic login failures, and redacted audit
  events are required by design.
- **Critical Tests — PASS**: Backend integration, frontend interaction, and end-to-end tests cover
  registration, attempted privilege escalation, duplicate email, login throttling, profile ownership,
  logout, inactivity, password change, other-session invalidation, and secret redaction.
- **Simplicity and Traceability — PASS**: Controllers bind HTTP requests and delegate to focused
  services. Identity and EF Core provide security/persistence rather than custom password code. React
  pages use focused components and one small auth client/context; no generic repository is introduced.
- **Accessibility — PASS**: Contracts distinguish validation/authentication outcomes, and frontend
  tests require labels, keyboard submission, visible focus, status announcements, and password-field
  clearing on failure.

**Post-design re-check**: PASS. `data-model.md`, `contracts/openapi.yaml`, and `quickstart.md` preserve
all gates. The login throttle is the only custom security record beyond Identity and is justified by
the specification's rolling 15-minute failure window and account-enumeration protections.

## Project Structure

### Documentation (this feature)

```text
specs/001-user-auth/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── openapi.yaml
└── tasks.md                  # Created later by /speckit.tasks
```

### Source Code (repository root)

```text
dotnet-backend/
├── dotnet-backend/
│   ├── Contracts/Auth/
│   ├── Controllers/
│   ├── Data/
│   ├── Models/
│   ├── Services/Auth/
│   ├── dotnet-backend.csproj
│   ├── dotnet-backend.slnx
│   └── Program.cs
└── dotnet-backend.Tests/
    ├── Integration/
    └── Unit/

react-frontend/
├── src/
│   ├── auth/
│   ├── components/
│   ├── pages/
│   └── test/
├── e2e/
└── package.json
```

**Structure Decision**: Preserve the user-provided `dotnet-backend/dotnet-backend` and
`react-frontend` scaffolds in their original locations and names. Add the backend test project beside
the existing API project without relocating or renaming the scaffold.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| None | N/A | N/A |
