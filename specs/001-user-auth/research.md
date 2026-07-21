# Phase 0 Research: User Registration and Login

## ASP.NET Core Identity

**Decision**: Use ASP.NET Core Identity with an EF Core `ApplicationDbContext`, custom thin
controllers, and a focused account service.

**Rationale**: Identity provides framework-maintained password hashing, email normalization, roles,
security stamps, and lockout primitives. Custom endpoints remain small while making automatic Author
assignment, audit writes, automatic sign-in, and password-change behavior explicit for students.

**Alternatives considered**:

- Custom users/password table: rejected because it duplicates security-sensitive framework behavior.
- Built-in Identity endpoint set without customization: rejected because registration must assign
  Author, create an audit event, and sign in automatically as one project-specific operation.

## Browser Authentication

**Decision**: Use the Identity application cookie with `HttpOnly`, `Secure`, `SameSite=Lax`, host-only
scope, 30-minute expiry, sliding expiration, and non-persistent sign-in. Return 401/403 for API calls.

**Rationale**: The app is browser-only. An encrypted cookie keeps credentials outside JavaScript and
supports Identity security-stamp invalidation without creating refresh-token storage and rotation.
Authenticated API requests define activity for the 30-minute timeout.

**Alternatives considered**:

- JWT and refresh tokens: rejected because browser storage, rotation, revocation, and inactivity
  tracking add complexity without a mobile or third-party client requirement.
- Server-side ticket store: deferred because exact revocation of copied cookies is outside the current
  threat model; HTTPS, short expiry, security stamps, and cookie flags are proportionate here.

## Antiforgery and Browser Topology

**Decision**: Expose frontend and API through one public origin. Use a Vite development proxy and an
antiforgery token endpoint; React sends the request token in `X-XSRF-TOKEN` for every unsafe request.

**Rationale**: Cookie authentication requires CSRF protection. Same-origin hosting avoids broad
credentialed CORS and produces the simplest explainable browser security model.

**Alternatives considered**:

- Separate production origins with credentialed CORS: rejected unless deployment later requires it;
  it broadens configuration and risks browser cookie incompatibilities.
- Rely on SameSite alone: rejected because it is defense-in-depth, not a replacement for antiforgery.

## Persistence

**Decision**: Use EF Core 8 with the SQL Server provider and SQL Server LocalDB for development and
integration tests. Keep Identity, login throttles, and security audit events in one context. Use a
normal SQL Server-compatible database when the app is deployed outside a development machine.

**Rationale**: SQL Server LocalDB is an explicit project requirement. It provides SQL Server query,
constraint, transaction, concurrency, migration, and true asynchronous I/O behavior without requiring
a shared database server during Windows development. Isolated LocalDB test databases preserve
provider parity and are created and removed by the test fixture.

**Alternatives considered**:

- SQLite: easier to install cross-platform, but rejected because it does not satisfy the stated
  LocalDB requirement and has different SQL, concurrency, migration, and asynchronous-I/O behavior.
- EF Core InMemory provider: rejected because it does not exercise relational constraints,
  transactions, migrations, or SQL Server behavior.

## Login Failure Window

**Decision**: Store a privacy-preserving login throttle keyed by a server-generated hash of normalized
email input. Track failures in a rolling 15-minute window and block attempts for 15 minutes at five
failures. Apply the same public response for known, unknown, invalid, and blocked identifiers.

**Rationale**: Native Identity lockout counts consecutive failures but does not implement the
specification's rolling observation window. Identifier hashing avoids retaining unknown email input
while equivalent behavior reduces account-enumeration signals. A transaction protects concurrent
updates.

**Alternatives considered**:

- Native Identity lockout only: simpler but does not meet FR-009's rolling-window behavior.
- Full login-attempt history: rejected because one bounded throttle record per identifier is enough
  for current behavior and easier to clean up.

## Password Change and Session Invalidation

**Decision**: Change passwords through Identity, update the security stamp, validate stamps on every
authenticated request at this scale, then refresh the current sign-in cookie.

**Rationale**: Other sessions carry the old stamp and become invalid while the current browser gets a
fresh cookie, matching the clarified lifecycle exactly.

**Alternatives considered**:

- Delayed stamp validation: scales to larger traffic but leaves other sessions valid temporarily.
- Persisted session table: rejected because the security stamp satisfies current requirements.

## Auditability

**Decision**: Persist append-only security audit events and also emit structured operational logs.
Store event type, outcome, timestamp, nullable user, correlation ID, and bounded request context; never
store passwords, cookies, tokens, request bodies, or raw unknown email addresses.

**Rationale**: The constitution and FR-017 require reviewable events. A focused audit service keeps
redaction consistent across account operations.

**Alternatives considered**:

- Text logs only: rejected because retention and querying are environment-dependent.
- Full request snapshots: rejected because they risk credential and personal-data disclosure.

## API Contract

**Decision**: Document the controller surface in OpenAPI 3.0 with dedicated request/response models,
`ProblemDetails`, and stable error codes. Keep frontend TypeScript types explicit beside the auth
client for this slice.

**Rationale**: OpenAPI matches the existing Swashbuckle scaffold. Explicit types are easier to study,
and current TypeScript 6 compatibility for contract generators should not be forced.

**Alternatives considered**:

- Generate TypeScript during this slice: deferred until the selected generator supports the
  scaffold's TypeScript version cleanly.
- GraphQL: rejected because the small command-oriented account surface does not benefit from it.

## Test Strategy

**Decision**: Use xUnit and `WebApplicationFactory` with isolated SQL Server LocalDB databases for
backend integration tests, Vitest and React Testing Library for component/state tests, and Playwright
for a small set of critical full journeys. Inject controllable time for lockout and expiry tests.

**Rationale**: Identity, cookies, antiforgery, EF constraints, and middleware must be exercised
together against the same database provider used in development. Focused frontend tests make loading,
errors, keyboard use, labels, and navigation readable.

**Alternatives considered**:

- Heavily mocked `UserManager`: rejected because it is brittle and bypasses the behavior selected by
  choosing Identity.
- Manual-only browser validation: rejected because authentication and authorization are
  constitutionally required automated coverage.

## Version and Upgrade Boundary

**Decision**: Keep this slice on the scaffold's .NET 8 target and align Microsoft Identity/EF/test
packages on one 8.0.x servicing line. Do not combine authentication with a framework upgrade.

**Rationale**: It minimizes unrelated change. .NET 8 reaches end of support in November 2026, so a
separate .NET 10 migration must be planned if the project continues beyond the course timeline.

**Alternatives considered**:

- Upgrade to .NET 10 inside this feature: rejected because it mixes platform migration risk with the
  first security feature.
