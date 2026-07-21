# Phase 0 Research: Games, Retrospectives, and Admin Moderation

## Existing Scaffold and Feature Boundary

**Decision**: Preserve `dotnet-backend/dotnet-backend` and
`dotnet-backend/dotnet-backend.Tests`; implement a backend-only slice and make no frontend or comment
changes.

**Rationale**: The existing .NET 8 API already provides Identity, SQL Server EF Core, cookie auth,
antiforgery, Problem Details, security-stamp validation, and LocalDB-capable integration fixtures.
Extending it minimizes unrelated work and follows the requested scope.

**Alternatives considered**:

- Move the API under `apps/`: rejected because relocating the original scaffold adds no feature value.
- Add React administration/authoring pages: rejected because frontend work is explicitly out of scope.
- Add comments with retrospectives: rejected because comments are a separate future slice.

## Service and Controller Boundaries

**Decision**: Use thin controllers with focused asynchronous game, retrospective, moderation, and user
administration services. Keep EF Core in those services through the existing DbContext; do not add a
generic repository.

**Rationale**: Controllers should own HTTP binding and response mapping while services make role,
ownership, state, transaction, and audit rules traceable. EF Core already supplies a unit of work and
query abstraction, so another data layer would obscure this small feature.

**Alternatives considered**:

- Put state transitions in controllers: rejected because lifecycle and transaction rules would be
  coupled to HTTP and harder to test.
- Add generic repositories and a mediator pipeline: rejected because there is no current reuse or
  orchestration need that justifies those abstractions.

## Persistence and Relationships

**Decision**: Add Games, Retrospectives, and ModerationRecords to the existing Identity
`ApplicationDbContext` using EF Core 8 and SQL Server LocalDB `ProjectModels` for development and tests.
Use restrictive foreign keys and retained states instead of cascade deletion.

**Rationale**: One context permits a domain mutation, immutable moderation record, and security audit
event to commit in one SQL transaction. SQL Server parity ensures rowversion, constraints, migrations,
and transaction behavior are exercised accurately.

**Alternatives considered**:

- Separate moderation/audit DbContext: rejected because it prevents a simple atomic transaction.
- EF Core InMemory or SQLite tests: rejected because neither reproduces LocalDB rowversion,
  constraints, migrations, and SQL Server transaction behavior.
- Hard deletion with nullable foreign keys: rejected because it violates authorship and retrospective
  preservation requirements.

## Game Archival and Concurrency

**Decision**: Model Game as Active or Archived, expose archival as an idempotent command, and use a SQL
Server `rowversion` concurrency token on updates and archive requests.

**Rationale**: Archival keeps the Game foreign key valid for historical retrospectives while blocking
new drafts. Rowversion makes stale writes fail with a retryable `409` rather than overwriting newer
catalog changes.

**Alternatives considered**:

- Delete games: rejected because linked retrospectives must survive with their Game.
- Last-write-wins timestamps: rejected because timestamps do not reliably detect every concurrent
  update.
- Client-generated versions: rejected because SQL Server can maintain an authoritative token.

## Retrospective State Machine

**Decision**: Store one status with values Draft, Published, Unpublished, and Removed. Authors may
create Drafts, edit their Draft or Published content, and transition Draft to Published. Admins may
transition Draft or Published to Unpublished or Removed, Unpublished to Removed, and Unpublished or
Removed to Draft through restore. Retrospectives also use `rowversion`.

**Rationale**: A single explicit state captures public visibility and moderation lock without
contradictory booleans. Restore to Draft returns publication control to the Author. Rowversion protects
both content edits and status changes from stale commands.

**Alternatives considered**:

- Separate publication and moderation flags: rejected because invalid combinations are easy to store.
- Let Authors republish Unpublished content: rejected because moderation remains locked until explicit
  Admin restoration.
- Restore directly to Published: rejected because the specification requires Author review and a new
  publication decision.

## Ownership and Visibility

**Decision**: Derive `AuthorId` from the authenticated principal. Public queries return only Published
retrospectives and active Games. Owners and Admins may retrieve private/moderated retrospectives;
non-owner Authors receive `404` for a private identifier to avoid confirming its existence. Existing
published retrospectives include safe Game details even after the Game is archived.

**Rationale**: Caller-supplied ownership is forgeable. Query-level visibility filtering prevents
accidental disclosure, while `404` makes private record enumeration less useful. Historical display
requires archived Games to remain resolvable through their retrospectives.

**Alternatives considered**:

- Accept `authorId` in requests: rejected because it enables ownership spoofing.
- Return `403` for another Author's draft: rejected because it confirms a private record exists.
- Hide published retrospectives when a Game is archived: rejected because archival must preserve
  retrospective history.

## Moderation History and Audit Consistency

**Decision**: Create an immutable ModerationRecord for each effective Admin retrospective action or
user deactivation, and expand the existing append-only SecurityAuditEvent stream for successful and
failed protected operations. Commit each successful domain mutation, ModerationRecord when applicable,
and success audit in one DbContext transaction. Record rejected attempts only after confirming no
domain mutation is pending; never store content bodies, credentials, cookies, or tokens in audit data.

**Rationale**: ModerationRecord is durable domain evidence containing actor, target, action, reason,
and time; SecurityAuditEvent captures broader security outcomes including ownership violations.
Atomic success commits prevent a changed state without its audit. Rejection audits remain coherent
because failures must not modify domain state.

**Alternatives considered**:

- Operational logs only: rejected because retention and queryability are deployment-dependent.
- Update one moderation row in place: rejected because restoration would erase prior actions.
- Best-effort audit after saving domain data: rejected because a second failure could leave incomplete
  history.

## Repeated Commands

**Decision**: Treat archive and already-inactive deactivation as idempotent: return the current result
without a second effective transition or ModerationRecord. Other commands whose requested transition
is invalid return `409`. Rowversion is required on Game and Retrospective state commands.

**Rationale**: This meets the repeated-submission edge cases without introducing a persisted generic
idempotency-key subsystem. Concurrency tokens distinguish retries based on current state from stale
updates.

**Alternatives considered**:

- Require idempotency keys on every command: deferred because no external retrying client or durable
  request-key requirement exists.
- Create duplicate audit/moderation rows for no-op retries: rejected because one effective state change
  must have one coherent trail.

## User Deactivation

**Decision**: Admin deactivation sets `ApplicationUser.IsActive` false, updates `UpdatedAtUtc`, rotates
the Identity security stamp, and writes ModerationRecord plus audit atomically. Deny self-deactivation;
the existing per-request security-stamp validation rejects old cookies on their next protected use.

**Rationale**: The user row and authored content remain intact while stamp rotation invalidates all
existing sessions. Login already rejects inactive users. The self-check avoids accidental Admin
lockout.

**Alternatives considered**:

- Delete or anonymize the user: rejected because retained authorship and audit relationships are
  required.
- Wait only for cookie expiry: rejected because existing sessions must be invalidated promptly.
- Add a persisted session table: rejected because the existing security-stamp mechanism meets the
  current requirement with less state.

## HTTP Contract and Antiforgery

**Decision**: Publish an OpenAPI 3.0 controller contract under `/api`, use the Identity cookie security
scheme, require `X-XSRF-TOKEN` on every POST/PUT/PATCH/DELETE operation, and represent rowversion bytes
as base64 strings. Return RFC 7807-style Problem Details with stable application codes.

**Rationale**: This matches the existing middleware and Swashbuckle setup. Explicit command resources
make authorization and transitions easy to understand; stable error classes support a later client.

**Alternatives considered**:

- JWT bearer authentication: rejected because the existing browser cookie and security-stamp flow is
  already appropriate.
- Encode rowversion in weak ETags only: rejected for this slice because explicit body tokens are easier
  to bind and test consistently across update commands.
- GraphQL: rejected because the surface is small and command-oriented.

## Test Strategy

**Decision**: Use xUnit and `WebApplicationFactory` with a unique migrated LocalDB database per fixture.
Cover APIs through real cookie, antiforgery, authorization, EF constraints, transactions, rowversion,
and security-stamp behavior; use controlled users and direct database assertions for immutable audit
and preservation checks.

**Rationale**: The highest risks cross framework boundaries and cannot be established by mocked unit
tests. Provider-real integration tests also prove atomicity and relationship behavior.

**Alternatives considered**:

- Mock DbSet/UserManager-heavy unit tests: rejected because they bypass selected framework behavior.
- Shared developer database: rejected because tests would be order-dependent and destructive.
- Manual-only API checks: rejected because role, lifecycle, and destructive operations require
  repeatable automated coverage.
