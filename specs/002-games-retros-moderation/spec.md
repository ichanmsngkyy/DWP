# Feature Specification: Games, Retrospectives, and Admin Moderation

**Feature Branch**: Not created (no `before_specify` branch hook configured)

**Created**: 2026-07-21

**Status**: Draft

**Input**: User description: "Add backend management for Games and Retrospectives. Admins can create
and update games. Authors can create, edit, and publish their own retrospectives for an existing game.
Admins can unpublish or remove retrospectives with a required moderation reason and can deactivate
users when necessary. Game deletion must not destroy existing retrospectives. All operations require
server-side role and ownership authorization, audit records, validation, and automated tests. Comments
and frontend work are out of scope."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Admin Manages the Game Catalog (Priority: P1)

An Admin adds games, corrects their details, and archives games that should no longer accept new
retrospectives. Visitors and Authors can retrieve active games, while existing retrospective history
continues to reference archived games.

**Why this priority**: Authors need an existing game before they can create a retrospective.

**Independent Test**: An Admin can create, update, list, and archive a game; an Author cannot perform
admin changes; archiving a game preserves every linked retrospective.

**Acceptance Scenarios**:

1. **Given** an authenticated Admin, **When** valid game details are submitted, **Then** an active game
   is created and the administrative action is audited.
2. **Given** an active game, **When** an Admin updates valid details, **Then** the changes and update
   timestamp are saved without changing linked retrospectives.
3. **Given** a game with retrospectives, **When** an Admin removes it from the active catalog, **Then**
   the game is archived and all retrospective relationships remain intact.
4. **Given** an Author or unauthenticated caller, **When** they attempt to create, update, or archive a
   game, **Then** the operation is denied and no game data changes.

---

### User Story 2 - Author Creates and Edits a Draft (Priority: P2)

An authenticated Author creates a retrospective for an active game and edits their own draft. Drafts
remain private to their author and Admins.

**Why this priority**: Draft ownership is the core authoring capability and establishes the Game,
Author, and Retrospective relationships.

**Independent Test**: An Author creates and edits a draft for an active game; another Author cannot
read or change it; creation for an archived or nonexistent game is rejected.

**Acceptance Scenarios**:

1. **Given** an authenticated Author and active game, **When** valid retrospective details are
   submitted, **Then** a draft owned by that Author is created.
2. **Given** an Author's draft, **When** the owner submits valid edits, **Then** the draft is updated.
3. **Given** another Author's draft, **When** a non-owner attempts to read or change it, **Then** the
   operation is denied without exposing private content.
4. **Given** an archived or nonexistent game, **When** an Author attempts to create a retrospective,
   **Then** no retrospective is created and a clear error is returned.

---

### User Story 3 - Author Publishes a Retrospective (Priority: P3)

An Author publishes their own valid draft without routine Admin approval. Published retrospectives
are publicly readable and remain associated with their Author and Game.

**Why this priority**: Publishing delivers the main value of the Game Retrospective website while
preserving author control required by the constitution.

**Independent Test**: The owner publishes a valid draft and a visitor can read it; non-owners cannot
publish it, and a moderated retrospective cannot be republished by its Author.

**Acceptance Scenarios**:

1. **Given** a valid draft, **When** its Author publishes it, **Then** its status becomes Published and
   the publication time is recorded.
2. **Given** another Author's draft, **When** a non-owner attempts to publish it, **Then** the operation
   is denied and the status remains unchanged.
3. **Given** a published retrospective, **When** a visitor requests it, **Then** the published content
   and safe Author/Game details are available.
4. **Given** an Admin-moderated retrospective, **When** its Author attempts to publish it, **Then** the
   operation is denied until an Admin explicitly restores it.

---

### User Story 4 - Admin Moderates Retrospectives (Priority: P4)

An Admin unpublishes, removes, or restores a retrospective using a required moderation reason. The
record, ownership, relationships, prior content, and moderation history are preserved.

**Why this priority**: Moderation protects the catalog while ensuring administrative actions are
intentional and reviewable.

**Independent Test**: An Admin moderates a retrospective with a valid reason and its visibility
changes correctly; missing reasons and non-Admin attempts fail; the record and history remain stored.

**Acceptance Scenarios**:

1. **Given** a published retrospective, **When** an Admin unpublishes it with a valid reason, **Then**
   it is hidden publicly, locked from Author publication, and the action is audited.
2. **Given** any non-removed retrospective, **When** an Admin removes it with a valid reason, **Then**
   it becomes Removed without deleting its Game, Author, content, or moderation history.
3. **Given** a moderated retrospective, **When** an Admin restores it with a reason, **Then** it returns
   to Draft for the Author to review and publish again.
4. **Given** a missing/invalid reason or non-Admin caller, **When** moderation is attempted, **Then** no
   state changes and the request is rejected.

---

### User Story 5 - Admin Deactivates a User (Priority: P5)

An Admin deactivates an Author account with a reason when necessary. The user loses protected access,
but their games relationships, retrospectives, and audit history remain intact.

**Why this priority**: User moderation is necessary but must not destroy authorship history.

**Independent Test**: An Admin deactivates an Author and the Author can no longer sign in or perform
protected actions, while existing published retrospectives remain readable and attributed.

**Acceptance Scenarios**:

1. **Given** an active Author, **When** an Admin deactivates the account with a valid reason, **Then**
   existing sessions are invalidated and future authentication/protected actions are denied.
2. **Given** a deactivated Author, **When** published retrospectives are viewed, **Then** the content
   and retained authorship remain available.
3. **Given** an Admin's own account, **When** self-deactivation is attempted, **Then** the operation is
   denied to prevent accidental administrative lockout.
4. **Given** a non-Admin or missing reason, **When** deactivation is attempted, **Then** the operation
   is denied and the user remains active.

### Edge Cases

- Concurrent updates to the same game or retrospective cannot silently overwrite a newer change.
- Repeated create or moderation submissions produce one effective state change and one coherent audit
  trail rather than duplicate records.
- An archived game remains readable when resolving a linked retrospective but cannot accept a new one.
- A retrospective cannot reference a missing Game or Author.
- Removed and unpublished retrospectives never appear in public results.
- Drafts never appear in public results and are not disclosed to non-owner Authors.
- Moderation reasons containing only whitespace are rejected.
- Deactivating a user who is already inactive is idempotent and does not destroy history.
- Failure during an audited state change leaves both the domain record and audit history consistent.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST allow only Admins to create games.
- **FR-002**: A game MUST contain a title, description, developer, publisher, release date, optional
  cover image reference, active/archive status, and creation/update timestamps.
- **FR-003**: The system MUST allow only Admins to update or archive games.
- **FR-004**: Archiving a game MUST preserve the game record and every linked retrospective.
- **FR-005**: Active games MUST be readable for catalog use; archived games MUST remain resolvable
  through existing retrospectives but MUST reject new retrospective creation.
- **FR-006**: The system MUST allow an authenticated Author to create a retrospective only for an
  existing active game.
- **FR-007**: A retrospective MUST contain one Game, one Author, title, content, lifecycle status,
  moderation state/reason when applicable, and creation/update/publication timestamps.
- **FR-008**: New retrospectives MUST begin in Draft status and MUST derive ownership from the
  authenticated Author rather than caller-supplied ownership data.
- **FR-009**: Authors MUST be able to read and edit their own Draft or Published retrospectives.
- **FR-010**: Authors MUST NOT read private drafts owned by another Author.
- **FR-011**: Authors MUST be able to publish their own valid Draft without Admin approval.
- **FR-012**: Published retrospectives MUST be publicly readable with safe Game and Author details.
- **FR-013**: Non-owners MUST NOT edit or publish another Author's retrospective.
- **FR-014**: Only Admins MUST be able to unpublish, remove, or restore a retrospective.
- **FR-015**: Every moderation action MUST require a trimmed reason from 10 to 500 characters.
- **FR-016**: Admin unpublish MUST hide the retrospective publicly and prevent Author publication
  until an Admin restores it.
- **FR-017**: Admin removal MUST preserve the retrospective record, content, ownership, Game link, and
  moderation history while hiding it from public results.
- **FR-018**: Admin restore MUST return a moderated retrospective to Draft and retain the complete
  moderation history.
- **FR-019**: Only Admins MUST be able to deactivate users, and Admins MUST NOT deactivate themselves.
- **FR-020**: User deactivation MUST invalidate existing sessions, deny future protected operations,
  and preserve authored retrospectives and audit records.
- **FR-021**: The system MUST record successful and failed game administration, retrospective
  publication/moderation, ownership violations, and user deactivation without storing secrets.
- **FR-022**: Every protected operation MUST enforce role and ownership authorization independently of
  any client behavior.
- **FR-023**: Validation or authorization failures MUST leave domain records and lifecycle states
  unchanged.
- **FR-024**: The system MUST detect conflicting concurrent updates and require the caller to retry
  with current data rather than silently losing changes.

### Cross-Cutting Requirements *(mandatory)*

- **Actors and Ownership**: Visitors may read active games and Published retrospectives. Authors own
  their retrospectives and control normal Draft-to-Published transitions. Admins manage games,
  retrospective moderation, and user deactivation but do not become content owners.
- **Lifecycle Rules**: Games transition from Active to Archived and are not hard-deleted in this
  feature. Retrospectives transition Draft to Published by their Author; Admin moderation transitions
  Draft/Published to Unpublished or Removed; Admin restore returns moderated content to Draft. Users
  transition Active to Deactivated while authored history remains stored.
- **Security and Privacy**: Authentication is required for all write operations. Role and ownership
  checks are authoritative. Private drafts and moderated content are disclosed only to their Author
  and Admins. Audit records contain identifiers/reasons but no credentials or authentication secrets.
- **Accessibility and Outcome States**: Frontend is out of scope. Backend outcomes MUST still provide
  stable, distinguishable validation, unauthenticated, forbidden, missing-record, conflict, and success
  results so a later accessible interface can present accurate feedback.
- **Required Test Coverage**: Automated tests MUST cover every role boundary, ownership rule, Game and
  Retrospective relationship, lifecycle transition, moderation reason, public/private visibility,
  concurrent conflict, audit event, user deactivation, and preservation rule.

### Key Entities *(include if feature involves data)*

- **Game**: Catalog record managed by Admins. It has descriptive/release fields, Active or Archived
  status, timestamps, and zero or more Retrospectives. Removal archives it; linked history is retained.
- **Retrospective**: Author-owned writing associated with exactly one Game and one User. It has title,
  content, Draft/Published/Unpublished/Removed status, timestamps, and moderation state. It is never
  hard-deleted by this feature.
- **ModerationRecord**: Immutable record of an Admin action against a Retrospective or User, including
  actor, target, action, reason, and timestamp. It remains after later restoration or deactivation.
- **User**: Existing authenticated Author/Admin identity. Deactivation changes access state and
  invalidates sessions without deleting authored content or audit history.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In acceptance testing, 100% of non-Admin game write attempts are denied without changing
  catalog data.
- **SC-002**: In acceptance testing, archiving any tested game preserves 100% of its linked
  retrospectives and prevents new retrospective creation for that game.
- **SC-003**: In acceptance testing, 100% of retrospective create/edit/publish attempts by non-owners
  are denied without exposing draft content or changing state.
- **SC-004**: Authors can create a valid draft and publish it in two or fewer successful operations,
  without Admin approval.
- **SC-005**: Published retrospectives appear in public results while Draft, Unpublished, and Removed
  retrospectives are excluded in every tested visibility case.
- **SC-006**: Every successful Admin moderation/deactivation operation has exactly one immutable record
  containing the Admin, target, action, reason, and time.
- **SC-007**: User deactivation prevents authentication/protected actions on the next attempt while
  preserving all tested authored retrospectives and audit history.
- **SC-008**: Fifty concurrent create/update attempts complete without duplicate relationships or
  silent lost updates; conflicts return a retryable outcome.
- **SC-009**: All automated backend tests pass with no authorization, lifecycle, relationship,
  preservation, or secret-redaction failures.

## Assumptions

- Existing authentication, Author/Admin roles, secure sessions, LocalDB persistence, and audit
  infrastructure from the user-auth feature are reused.
- Game removal means archival rather than hard deletion.
- Retrospective removal is a retained Removed state rather than physical deletion.
- Admin user removal means deactivation rather than physical deletion.
- Admin-restored retrospectives return to Draft so Authors review before publishing again.
- Published content is publicly readable; private/moderated content is limited to its Author and Admins.
- Editing a Published retrospective keeps it Published unless an Admin moderation lock exists.
- Comments, reactions, frontend pages/components, image upload/storage, email notifications, and user
  reactivation are outside this feature.
