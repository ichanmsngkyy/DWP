# Data Model: Games, Retrospectives, and Admin Moderation

## Overview

The feature extends the existing Identity `ApplicationDbContext`. Games and Retrospectives are retained
domain records. ModerationRecord is append-only domain history for Admin moderation and deactivation;
the existing SecurityAuditEvent remains the broader security audit stream. All timestamps are UTC.

## Game

| Field | Type | Required | Rules |
|-------|------|----------|-------|
| Id | long | Yes | Database-generated primary key |
| Title | string(200) | Yes | Trimmed; 1-200 characters |
| Description | string(4000) | Yes | Trimmed; 1-4000 characters |
| Developer | string(200) | Yes | Trimmed; 1-200 characters |
| Publisher | string(200) | Yes | Trimmed; 1-200 characters |
| ReleaseDate | date | Yes | Calendar date; future dates are allowed for announced/upcoming games |
| CoverImageUrl | string(2048), nullable | No | Absolute HTTPS URL only; reference, not uploaded content |
| Status | string/enum | Yes | `Active` or `Archived`; defaults to `Active` |
| CreatedAtUtc | datetimeoffset | Yes | Set once by the server |
| UpdatedAtUtc | datetimeoffset | Yes | Set on every effective update/archive |
| RowVersion | rowversion/byte[8] | Yes | SQL Server-generated optimistic concurrency token; API uses base64 |

### Relationships and constraints

- One Game has zero or more Retrospectives; every Retrospective has exactly one Game.
- `Retrospective.GameId` uses `DeleteBehavior.Restrict`; this feature exposes no hard delete.
- Index `(Status, Title)` supports active catalog queries; `Title` is not globally unique because
  distinct releases may share a title.
- A database check constraint limits Status to Active/Archived.
- Archival is one-way in this feature. Repeating archive on an already Archived game is a no-op and
  does not produce a second effective audit event.
- Archived Games cannot receive new Retrospectives but remain available in linked retrospective
  projections. General public game lists/details expose only Active Games; Admin queries may include
  Archived records.

## Retrospective

| Field | Type | Required | Rules |
|-------|------|----------|-------|
| Id | long | Yes | Database-generated primary key |
| GameId | long | Yes | FK to an existing Game |
| AuthorId | string | Yes | FK to `ApplicationUser`; derived from authenticated principal |
| Title | string(200) | Yes | Trimmed; 1-200 characters |
| Content | string(50000) | Yes | Trimmed; 1-50000 characters |
| Status | string/enum | Yes | Draft, Published, Unpublished, or Removed; defaults to Draft |
| CreatedAtUtc | datetimeoffset | Yes | Set once by the server |
| UpdatedAtUtc | datetimeoffset | Yes | Set on each effective content or state change |
| PublishedAtUtc | datetimeoffset, nullable | No | Set when published; cleared on Admin moderation/restore |
| RowVersion | rowversion/byte[8] | Yes | SQL Server-generated concurrency token; API uses base64 |

### Relationships and constraints

- Exactly one Game and one ApplicationUser Author are required.
- Game and Author foreign keys both use `DeleteBehavior.Restrict`; game archival and user deactivation
  do not change either relationship.
- One Retrospective has zero or more ModerationRecords.
- Index `(Status, PublishedAtUtc DESC)` supports public lists; `(AuthorId, UpdatedAtUtc DESC)` supports
  owner lists; `GameId` supports game filtering.
- A database check constraint limits Status to the four canonical values.
- `PublishedAtUtc` is non-null only while Status is Published. Publishing sets it to current UTC;
  moderation or restore clears it. A later publication sets a new time while immutable moderation
  history preserves why the prior publication ended.
- New records require an Active Game and an active Author. This active-state check is transactional
  application logic; FK constraints independently prevent missing references.
- Authors may edit only their own Draft or Published records. Editing Published content leaves it
  Published and updates neither ownership nor publication time.
- Draft, Unpublished, and Removed content is excluded from public queries. Owners and Admins may read
  it; a different Author receives not-found semantics so private existence is not disclosed.

### State transitions

| Current | Actor/action | Next | Additional effects |
|---------|--------------|------|--------------------|
| New | Active Author creates for Active Game | Draft | AuthorId derived from session |
| Draft | Owner publishes | Published | Set PublishedAtUtc |
| Draft | Admin unpublishes with reason | Unpublished | Add ModerationRecord; remains private |
| Published | Admin unpublishes with reason | Unpublished | Clear PublishedAtUtc; add ModerationRecord |
| Draft | Admin removes with reason | Removed | Add ModerationRecord |
| Published | Admin removes with reason | Removed | Clear PublishedAtUtc; add ModerationRecord |
| Unpublished | Admin removes with reason | Removed | Add ModerationRecord |
| Unpublished | Admin restores with reason | Draft | Clear PublishedAtUtc; add ModerationRecord |
| Removed | Admin restores with reason | Draft | Clear PublishedAtUtc; add ModerationRecord |

All unlisted transitions fail with `409 Conflict`. Authors cannot publish Unpublished/Removed content,
and Admin restoration never publishes content. Every mutation compares RowVersion; a stale token fails
with `409` and returns no changed state.

## ModerationRecord

Immutable record for an effective Admin moderation or user-deactivation action.

| Field | Type | Required | Rules |
|-------|------|----------|-------|
| Id | long | Yes | Database-generated primary key |
| AdminUserId | string | Yes | FK to acting ApplicationUser; actor must hold Admin role |
| TargetType | string/enum | Yes | `Retrospective` or `User` |
| RetrospectiveId | long, nullable | Conditional | Required only for Retrospective target |
| TargetUserId | string, nullable | Conditional | Required only for User target |
| Action | string/enum | Yes | `Unpublish`, `Remove`, `Restore`, or `DeactivateUser` |
| Reason | string(500) | Yes | Trimmed; 10-500 characters |
| FromState | string(32) | Yes | Prior canonical status (`Active` for user deactivation) |
| ToState | string(32) | Yes | Resulting status (`Deactivated` for user deactivation) |
| OccurredAtUtc | datetimeoffset | Yes | Server clock at effective transition |
| CorrelationId | string(100) | Yes | Links domain history and SecurityAuditEvent |

### Relationships and immutability

- Exactly one target FK is non-null, enforced by a check constraint matching TargetType.
- Retrospective, target user, and acting Admin foreign keys use `DeleteBehavior.Restrict`; this feature
  never deletes those principals.
- Valid action/target combinations are constrained: retrospective allows Unpublish/Remove/Restore;
  user allows DeactivateUser only.
- Indexes cover `(RetrospectiveId, OccurredAtUtc)`, `(TargetUserId, OccurredAtUtc)`, and
  `(AdminUserId, OccurredAtUtc)`.
- Application DbContext guards reject Modified or Deleted states for ModerationRecord, as they already
  do for SecurityAuditEvent. No update/delete API exists.
- Idempotent no-op archive/deactivation requests do not create ModerationRecords. Game archive is a
  catalog audit event, not content/user moderation history.

## ApplicationUser Extension

Existing Identity fields and authentication rules remain in force.

| Field | Type | Required | Rules added/used by this feature |
|-------|------|----------|----------------------------------|
| Id | string | Yes | Existing Identity key and Retrospective.AuthorId target |
| DisplayName | string(50) | Yes | Safe author projection in published responses |
| IsActive | boolean | Yes | Existing field; true means protected operations/sign-in allowed |
| SecurityStamp | protected string | Yes | Rotated during effective deactivation |
| UpdatedAtUtc | datetimeoffset | Yes | Updated during effective deactivation |

### Deactivation state

```text
Active
  -> Deactivated: another Admin supplies a valid reason

Deactivated
  -> Deactivated: repeated request is an idempotent no-op
```

- Admins cannot deactivate themselves. Reactivation is outside scope.
- Effective deactivation sets IsActive=false, rotates SecurityStamp, updates UpdatedAtUtc, and creates
  ModerationRecord plus success audit in one transaction.
- Existing cookie principals carry the old stamp and fail validation on the next protected request.
- New login and all protected operations reject inactive users. Published Retrospectives remain public
  with retained safe attribution.

## SecurityAuditEvent Extension

The existing append-only entity is expanded with canonical event types/reason codes; it is not exposed
by this feature's public contract.

### Event types

- `GameCreateSucceeded`, `GameCreateFailed`, `GameUpdateSucceeded`, `GameUpdateFailed`,
  `GameArchiveSucceeded`, `GameArchiveFailed`
- `RetrospectiveCreateSucceeded`, `RetrospectiveCreateFailed`, `RetrospectiveEditSucceeded`,
  `RetrospectiveEditFailed`, `RetrospectivePublishSucceeded`, `RetrospectivePublishFailed`
- `RetrospectiveModerationSucceeded`, `RetrospectiveModerationFailed`
- `OwnershipViolation`, `UserDeactivationSucceeded`, `UserDeactivationFailed`, `SessionsInvalidated`

### Audit rules

- Store actor/known target identifiers, event/outcome, stable reason code, timestamp, correlation ID,
  and bounded request metadata. Never store retrospective content, credentials, cookies, antiforgery
  values, or complete request bodies.
- Successful mutation, success audit, and ModerationRecord where applicable are saved in one explicit
  transaction. Any failure rolls back all three.
- Validation/authorization/conflict failures leave domain entities unchanged; a bounded failed audit is
  appended only from a clean change tracker/transaction.
- Database permissions and application guards make SecurityAuditEvent and ModerationRecord append-only.

## Request Validation and Concurrency

- Trim all human-entered strings except opaque URLs/tokens before validating and storing them.
- Reject whitespace-only values, unknown enum values, caller-supplied Author/Admin identity, and
  malformed/non-8-byte base64 row versions.
- Validate CoverImageUrl as absolute HTTPS and store no image bytes.
- Every Game update/archive and Retrospective edit/publish/moderation command requires the last observed
  RowVersion. EF Core marks it as the original concurrency value.
- Convert `DbUpdateConcurrencyException` to `409 Conflict` with stable `concurrency_conflict`; clients
  re-read the resource before retrying.
- Database unique/FK/check/concurrency exceptions are mapped to stable Problem Details without leaking
  SQL, connection, or personal details.

## Migration and Test Notes

- Add the new tables, FKs, indexes, checks, enum string conversions, and rowversion columns in one
  reviewed EF Core migration; do not rebuild or relocate existing Identity tables.
- Local development and integration tests use `(localdb)\ProjectModels`. Each integration fixture uses
  a uniquely named database, applies real migrations, and deletes it during cleanup.
- Transaction tests induce audit failure and assert neither domain state nor moderation history commits.
- Concurrency tests load the same row/version twice, commit one command, and assert the stale command
  receives conflict without overwriting the winner.
