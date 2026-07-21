<!--
Sync Impact Report
- Version change: unratified template -> 1.0.0
- Modified principles:
  - Template Principle 1 -> I. Deliver Small Vertical Slices
  - Template Principle 2 -> II. Preserve Ownership and Lifecycle Integrity
  - Template Principle 3 -> III. Enforce Security at Every Boundary
  - Template Principle 4 -> IV. Test Critical Behavior
  - Template Principle 5 -> V. Keep the System Simple and Traceable
- Added sections:
  - Domain and Technology Constraints
  - Development Workflow and Quality Gates
- Removed sections: None; template sections were concretized.
- Templates requiring updates:
  - ✅ .specify/templates/plan-template.md
  - ✅ .specify/templates/spec-template.md
  - ✅ .specify/templates/tasks-template.md
  - ✅ .specify/templates/checklist-template.md
- Runtime and command guidance requiring updates:
  - ✅ AGENTS.md
  - ✅ .opencode/commands/speckit.constitution.md
  - ✅ .opencode/commands/speckit.checklist.md
  - ✅ .opencode/commands/speckit.implement.md
  - ✅ .opencode/commands/speckit.tasks.md
- Deferred items: None.
-->
# Game Retrospective Constitution

## Core Principles

### I. Deliver Small Vertical Slices
Every feature MUST be planned and delivered as the smallest independently useful user journey across
the React interface, ASP.NET Core API, domain logic, and persistence that it needs. Each slice MUST
have explicit acceptance criteria and MUST be validated before a lower-priority slice begins. New
layers, projects, interfaces, or generic abstractions MUST have a concrete current use. This keeps the
project understandable, demonstrable, and resistant to speculative complexity.

### II. Preserve Ownership and Lifecycle Integrity
Games, users, comments, and retrospectives MUST have explicit ownership and relationship rules.
Authors MUST be able to create, edit, and publish their own retrospectives without routine admin
approval. Only authorized owners or admins MAY change protected content. Retrospective state changes,
including draft, published, and unpublished or removed outcomes, MUST be valid and intentional.
Administrative removal of a comment, retrospective, or user account MUST record a reason and MUST
not silently corrupt related data. These rules protect authorship while allowing necessary moderation.

### III. Enforce Security at Every Boundary
Authentication MUST protect all non-public operations. Authorization MUST be checked on the server
for every owner-only or admin-only operation; hiding controls in React is not authorization. Inputs
MUST be validated at request and form boundaries, passwords MUST use framework-approved secure
storage and reset practices, and responses MUST avoid exposing credentials or unnecessary personal
data. Admin privileges MUST be limited to required operations such as adding or maintaining games and
moderating comments, retrospectives, or users. Security-sensitive actions MUST be auditable.

### IV. Test Critical Behavior
Automated tests MUST cover authentication, role authorization, ownership rules, retrospective
publication and moderation transitions, validation, and destructive admin operations. API contracts
and integrations that connect users, games, comments, and retrospectives MUST be tested when added or
changed. Critical React journeys MUST have repeatable validation for success, loading, empty, error,
and unauthorized states. Tests MUST run in the narrowest relevant scope during development and the
complete available suite MUST pass before a feature is considered complete.

### V. Keep the System Simple and Traceable
ASP.NET Core controllers MUST remain thin, business rules MUST live in focused services, dependencies
MUST use constructor injection, and I/O paths MUST be asynchronous. React MUST use focused function
components with explicit state transitions and readable conditional rendering. Mapping and domain
rules MUST remain visible rather than hidden behind unnecessary generic helpers. Relevant docs MUST
be updated with code so a student can trace a request from interface to persistence and explain the
decision that produced each behavior.

## Domain and Technology Constraints

- The core domain MUST model users, games, retrospectives, and comments. Admin is a user role, not a
  separate user identity model.
- A retrospective MUST reference one author and one game. A comment MUST reference its author and
  retrospective. Deletion behavior and relationship constraints MUST be specified before persistence
  changes are implemented.
- Authors MUST control publication of their own retrospectives. Admin moderation MUST be exceptional,
  authorized, and accompanied by a stored reason when content or access is removed.
- Admin-only game management MUST include adding games; editing or removing games MUST define how
  existing retrospectives are preserved before those operations are enabled.
- The backend MUST follow the `dotnet-logic` skill for ASP.NET Core boundaries. The frontend MUST
  follow the `react-logic` skill for React component and state design.
- User-facing flows MUST support keyboard use, associated form labels, understandable validation,
  visible focus, and clear loading, empty, error, publication, and moderation states.

## Development Workflow and Quality Gates

1. Specifications MUST identify actors, ownership, permissions, state transitions, destructive
   outcomes, accessibility needs, and independently testable acceptance scenarios.
2. Plans MUST pass the Constitution Check before research and again after design. Any exception MUST
   be recorded in Complexity Tracking with a rejected simpler alternative.
3. Tasks MUST be grouped into independently useful user-story slices. Required tests, security checks,
   relationship constraints, and documentation MUST be part of the owning slice, not deferred as
   optional polish.
4. Backend and frontend skills MUST be loaded before writing code in their respective areas.
5. Every slice MUST run its narrowest relevant validation immediately after implementation. A feature
   is complete only when required tests pass, acceptance scenarios are met, and affected docs agree
   with the delivered behavior.

## Governance

This constitution supersedes conflicting project practices and generated guidance. Amendments MUST
state the reason, identify affected principles and artifacts, update dependent templates and runtime
guidance, and provide migration guidance when existing behavior or data is affected. Approval by the
project owner is required before an amendment takes effect.

Constitution versions use semantic versioning: MAJOR for incompatible principle removals or
redefinitions, MINOR for new principles or materially expanded obligations, and PATCH for
clarifications that do not change required behavior. Every feature plan and code review MUST verify
constitutional compliance. Unjustified violations block delivery; approved exceptions MUST be
documented in the plan's Complexity Tracking section and revisited before release. `AGENTS.md` and the
active skills provide runtime implementation guidance but cannot override this constitution.

**Version**: 1.0.0 | **Ratified**: 2026-07-21 | **Last Amended**: 2026-07-21
