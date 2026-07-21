---

description: "Executable tasks for user registration and login"
---

# Tasks: User Registration and Login

**Input**: Design documents from `specs/001-user-auth/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/openapi.yaml`, `quickstart.md`

**Tests**: Authentication tests are required by the feature specification and project constitution. Write each listed test before its corresponding implementation and confirm it detects missing behavior.

**Organization**: Tasks are grouped by user story. Backend tests and behavior come before the React portion of each story, while every completed phase remains demonstrable end to end.

**Scaffold paths (authoritative)**: Preserve the user's scaffold. Any remaining task reference to
`apps/backend/GameRetrospective.Api` resolves to `dotnet-backend/dotnet-backend`,
`apps/backend/GameRetrospective.Api.Tests` resolves to `dotnet-backend/dotnet-backend.Tests`,
`apps/backend/GameRetrospective.slnx` resolves to
`dotnet-backend/dotnet-backend/dotnet-backend.slnx`, and `apps/frontend` resolves to
`react-frontend`. These mappings prevent any future relocation or rename.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: May run in parallel because the task changes different files and has no incomplete dependency.
- **[Story]**: Maps the task to a user story from `spec.md`.
- Every task includes an exact project-relative path.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Normalize the scaffold and install the dependencies required by the approved plan.

- [x] T001 Preserve the ASP.NET Core scaffold and solution at `dotnet-backend/dotnet-backend/` and `dotnet-backend/dotnet-backend/dotnet-backend.slnx`
- [x] T002 [P] Preserve the React TypeScript scaffold at `react-frontend/` without tracking `node_modules/` or `dist/`
- [x] T003 Create the xUnit project at `dotnet-backend/dotnet-backend.Tests/GameRetrospective.Api.Tests.csproj` and add both backend projects to `dotnet-backend/dotnet-backend/dotnet-backend.slnx`
- [x] T004 Add ASP.NET Core Identity EF, EF Core SQL Server, EF design, and MVC testing package references to `dotnet-backend/dotnet-backend/dotnet-backend.csproj` and `dotnet-backend/dotnet-backend.Tests/GameRetrospective.Api.Tests.csproj`
- [x] T005 [P] Add Vitest, React Testing Library, jest-dom, user-event, jsdom, and Playwright dependencies and scripts to `react-frontend/package.json`
- [x] T006 Remove the WeatherForecast starter endpoint and model from `dotnet-backend/dotnet-backend/Controllers/WeatherForecastController.cs` and `dotnet-backend/dotnet-backend/WeatherForecast.cs`
- [x] T007 [P] Update `.gitignore` for `dotnet-backend/**/bin/`, `dotnet-backend/**/obj/`, `react-frontend/node_modules/`, `react-frontend/dist/`, Playwright artifacts, LocalDB files, and local secret settings

**Checkpoint**: Both relocated scaffolds restore, the backend solution builds, and frontend lint/build still pass.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Establish Identity, SQL LocalDB, cookie/antiforgery security, auditability, test infrastructure, and shared React authentication state.

**CRITICAL**: Complete this phase before implementing any user story.

- [x] T008 Create the Identity-derived user model and timestamp/profile fields in `apps/backend/GameRetrospective.Api/Models/ApplicationUser.cs`
- [x] T009 [P] Create append-only security audit enums and entity in `apps/backend/GameRetrospective.Api/Models/SecurityAuditEvent.cs`
- [x] T010 [P] Define canonical Author/Admin names and authentication policy constants in `apps/backend/GameRetrospective.Api/Services/Auth/AuthConstants.cs`
- [x] T011 Configure Identity tables, the unique normalized-email index, audit indexes, and SQL Server mappings in `apps/backend/GameRetrospective.Api/Data/ApplicationDbContext.cs`
- [x] T012 Configure the LocalDB connection, password policy, secure 30-minute sliding cookie, every-request security-stamp validation, API 401/403 responses, antiforgery, and authorization in `apps/backend/GameRetrospective.Api/Program.cs`
- [x] T013 Implement idempotent Author/Admin role seeding without public Admin assignment in `apps/backend/GameRetrospective.Api/Data/IdentitySeedService.cs`
- [x] T014 Implement asynchronous redacted audit persistence in `apps/backend/GameRetrospective.Api/Services/Auth/SecurityAuditService.cs`
- [x] T015 [P] Add shared `ProblemDetails` error-code mapping in `apps/backend/GameRetrospective.Api/Contracts/ApiProblemCodes.cs`
- [x] T016 Implement the anonymous antiforgery token endpoint from the contract in `apps/backend/GameRetrospective.Api/Controllers/AntiforgeryController.cs`
- [x] T017 Create and apply the initial Identity/audit SQL Server migration under `apps/backend/GameRetrospective.Api/Data/Migrations/`
- [x] T018 Create a `WebApplicationFactory` fixture with unique migrated LocalDB databases, cookie handling, antiforgery helpers, controllable time, and cleanup in `dotnet-backend/dotnet-backend.Tests/Integration/AuthWebApplicationFactory.cs`
- [x] T019 [P] Configure Vitest, jest-dom, jsdom, and shared render helpers in `apps/frontend/vite.config.ts` and `apps/frontend/src/test/testSetup.ts`
- [x] T020 Configure the `/api` HTTPS development proxy in `apps/frontend/vite.config.ts`
- [x] T021 Define shared TypeScript auth contracts and a credentialed antiforgery-aware fetch helper in `apps/frontend/src/auth/authTypes.ts` and `apps/frontend/src/auth/authClient.ts`
- [x] T022 Create readable authentication state and route orchestration with function components in `apps/frontend/src/auth/AuthProvider.tsx` and `apps/frontend/src/App.tsx`

**Checkpoint**: Migrations create the LocalDB schema, roles seed safely, antiforgery tokens can be issued, and backend/frontend test runners start successfully.

---

## Phase 3: User Story 1 - Register an Author Account (Priority: P1) — MVP

**Goal**: A visitor registers exactly one Author account, is signed in automatically, and reaches a protected dashboard without gaining Admin privileges.

**Independent Test**: Submit valid registration data and confirm the resulting user has only the Author role, receives an authenticated cookie, and reaches the dashboard; verify duplicate email and injected Admin input cannot create another or privileged account.

### Tests for User Story 1

- [x] T023 [P] [US1] Add registration contract/integration tests for valid creation, automatic cookie sign-in, Author-only assignment, duplicate normalized email, repeated submission, invalid fields, and injected role data in `dotnet-backend/dotnet-backend.Tests/Integration/RegistrationTests.cs`
- [x] T024 [P] [US1] Add focused registration-service tests for explicit Author assignment, Identity error mapping, and audit redaction in `dotnet-backend/dotnet-backend.Tests/Unit/RegistrationServiceTests.cs`
- [x] T025 [P] [US1] Add accessible registration form tests for labels, keyboard submission, loading, field errors, duplicate conflict, password clearing, and dashboard navigation in `react-frontend/src/pages/RegisterPage.test.tsx`
- [x] T026 [P] [US1] Add the registration/automatic-login browser journey in `react-frontend/e2e/registration.spec.ts`

### Implementation for User Story 1

- [x] T027 [P] [US1] Define registration request, profile response, and validation models with no role input in `dotnet-backend/dotnet-backend/Contracts/Auth/RegisterRequest.cs` and `dotnet-backend/dotnet-backend/Contracts/Auth/UserProfileResponse.cs`
- [x] T028 [US1] Implement asynchronous registration, fixed Author assignment, audit writes, duplicate-race handling, and automatic sign-in in `dotnet-backend/dotnet-backend/Services/Auth/AccountService.cs`
- [x] T029 [US1] Add the thin `POST /api/auth/register` endpoint and contract responses in `dotnet-backend/dotnet-backend/Controllers/AuthController.cs`
- [x] T030 [P] [US1] Build the accessible registration form with explicit loading/error/success states in `react-frontend/src/pages/RegisterPage.tsx`
- [x] T031 [P] [US1] Build the minimal protected landing page in `react-frontend/src/pages/DashboardPage.tsx`
- [x] T032 [US1] Connect registration to `react-frontend/src/auth/authClient.ts`, update `react-frontend/src/auth/AuthProvider.tsx`, and route successful registration to the dashboard in `react-frontend/src/App.tsx`
- [x] T033 [US1] Run the US1 backend, frontend, and browser tests and record the MVP validation result in `specs/001-user-auth/quickstart.md`

**Checkpoint**: User Story 1 is a complete independently demonstrable MVP.

---

## Phase 4: User Story 2 - Log In and Log Out Securely (Priority: P2)

**Goal**: Authors and Admins can log in and out with generic failures, rolling-window blocking, secure cookie expiry, and auditable outcomes.

**Independent Test**: Seed a user, log in successfully, access a protected endpoint, log out, and confirm access ends; then use controlled time to verify five failures in 15 minutes block known and unknown identifiers without distinguishable public responses and that 30 minutes of inactivity expires a session.

### Tests for User Story 2

- [x] T034 [P] [US2] Add login/logout contract tests for valid credentials, generic failures, cookie flags, antiforgery rejection, logout, and unauthenticated access in `dotnet-backend/dotnet-backend.Tests/Integration/LoginLogoutTests.cs`
- [x] T035 [P] [US2] Add rolling-window, concurrency, known/unknown identifier equivalence, 15-minute unblock, and 30-minute session-expiry tests in `dotnet-backend/dotnet-backend.Tests/Integration/LoginThrottleTests.cs`
- [x] T036 [P] [US2] Add login-throttle unit tests for identifier hashing, stale-failure pruning, threshold calculation, and secret redaction in `dotnet-backend/dotnet-backend.Tests/Unit/LoginThrottleServiceTests.cs`
- [x] T037 [P] [US2] Add accessible login tests for keyboard use, loading, generic errors, password clearing, expired sessions, and logout state in `react-frontend/src/pages/LoginPage.test.tsx`
- [x] T038 [P] [US2] Add login, blocking, inactivity-expiry, and logout browser journeys in `react-frontend/e2e/login.spec.ts`

### Implementation for User Story 2

- [x] T039 [P] [US2] Create the rowversion-protected rolling-window throttle model in `dotnet-backend/dotnet-backend/Models/LoginThrottle.cs`
- [x] T040 [US2] Map `LoginThrottle` and add its SQL Server migration in `dotnet-backend/dotnet-backend/Data/ApplicationDbContext.cs` and `dotnet-backend/dotnet-backend/Data/Migrations/`
- [x] T041 [US2] Implement keyed identifier hashing, transactional failure tracking, concurrency retry, blocking, cleanup, and success reset in `dotnet-backend/dotnet-backend/Services/Auth/LoginThrottleService.cs`
- [x] T042 [US2] Add asynchronous login/logout orchestration with generic public outcomes and redacted audit events in `dotnet-backend/dotnet-backend/Services/Auth/AccountService.cs`
- [x] T043 [P] [US2] Define login request and authentication-problem models in `dotnet-backend/dotnet-backend/Contracts/Auth/LoginRequest.cs` and `dotnet-backend/dotnet-backend/Contracts/Auth/AuthenticationProblem.cs`
- [x] T044 [US2] Add thin `POST /api/auth/login` and `POST /api/auth/logout` endpoints in `dotnet-backend/dotnet-backend/Controllers/AuthController.cs`
- [x] T045 [P] [US2] Build the accessible login page in `react-frontend/src/pages/LoginPage.tsx`
- [x] T046 [US2] Add login/logout calls, 401 session-expiry handling, and auth-state clearing in `react-frontend/src/auth/authClient.ts` and `react-frontend/src/auth/AuthProvider.tsx`
- [x] T047 [US2] Route anonymous, authenticated, expired, and signed-out states in `react-frontend/src/App.tsx`
- [x] T048 [US2] Run the US2 backend, frontend, and browser tests and record login/session validation in `specs/001-user-auth/quickstart.md`

**Checkpoint**: Registration still works and login/logout is independently testable with controlled security timing.

---

## Phase 5: User Story 3 - View My Profile (Priority: P3)

**Goal**: An authenticated user can view only their own display name, email, and assigned role without credential fields or role-edit controls.

**Independent Test**: Sign in as one user, request the profile, and confirm only that user's safe fields are returned; anonymous access returns 401 and supplying another identifier cannot change the selected profile.

### Tests for User Story 3

- [x] T049 [P] [US3] Add profile authorization/contract tests for own-user derivation, anonymous 401, safe response fields, and ignored foreign identifiers in `dotnet-backend/dotnet-backend.Tests/Integration/ProfileTests.cs`
- [ ] T050 [P] [US3] Add profile page tests for loading, safe fields, visible non-editable role, keyboard navigation, 401 redirection, and error states in `apps/frontend/src/pages/ProfilePage.test.tsx`
- [ ] T051 [P] [US3] Add the authenticated and unauthorized profile browser journeys in `apps/frontend/e2e/profile.spec.ts`

### Implementation for User Story 3

- [x] T052 [US3] Implement current-user lookup and explicit safe profile mapping in `dotnet-backend/dotnet-backend/Services/Auth/AccountService.cs`
- [x] T053 [US3] Add the thin authenticated `GET /api/profile/me` endpoint deriving identity from claims in `dotnet-backend/dotnet-backend/Controllers/ProfileController.cs`
- [ ] T054 [P] [US3] Build the accessible read-only profile page in `apps/frontend/src/pages/ProfilePage.tsx`
- [ ] T055 [US3] Connect profile loading and protected routing in `apps/frontend/src/auth/authClient.ts` and `apps/frontend/src/App.tsx`
- [ ] T056 [US3] Run the US3 backend, frontend, and browser tests and record profile-ownership validation in `specs/001-user-auth/quickstart.md`

**Checkpoint**: Profile access is independently testable and remains server-authorized.

---

## Phase 6: User Story 4 - Change My Password (Priority: P4)

**Goal**: An authenticated user changes their password using the current password, invalidates other sessions, and keeps the current session active.

**Independent Test**: Sign in through two browser contexts, change the password in one, confirm that context remains active, confirm the other receives 401, and verify the old password fails while the new password succeeds.

### Tests for User Story 4

- [x] T057 [P] [US4] Add password-change integration tests for current-password verification, policy errors, same-password rejection, old/new login behavior, audit redaction, current-session refresh, and other-session invalidation in `dotnet-backend/dotnet-backend.Tests/Integration/ChangePasswordTests.cs`
- [x] T058 [P] [US4] Add password-change service tests for Identity error mapping and security-stamp refresh outcomes in `dotnet-backend/dotnet-backend.Tests/Unit/ChangePasswordServiceTests.cs`
- [ ] T059 [P] [US4] Add accessible password form tests for labels, keyboard use, loading, mismatch/policy/current-password errors, password clearing, and success status in `apps/frontend/src/pages/ChangePasswordPage.test.tsx`
- [ ] T060 [P] [US4] Add the two-session password-change browser journey in `apps/frontend/e2e/change-password.spec.ts`

### Implementation for User Story 4

- [x] T061 [P] [US4] Define the password-change request model and validation in `dotnet-backend/dotnet-backend/Contracts/Auth/ChangePasswordRequest.cs`
- [x] T062 [US4] Implement current-user password change, same-password rejection, security-stamp update, current-cookie refresh, other-session invalidation, and audit writes in `dotnet-backend/dotnet-backend/Services/Auth/AccountService.cs`
- [x] T063 [US4] Add the thin authenticated `POST /api/profile/change-password` endpoint in `dotnet-backend/dotnet-backend/Controllers/ProfileController.cs`
- [ ] T064 [P] [US4] Build the accessible password-change page in `apps/frontend/src/pages/ChangePasswordPage.tsx`
- [ ] T065 [US4] Connect password change and current-session refresh behavior in `apps/frontend/src/auth/authClient.ts`, `apps/frontend/src/auth/AuthProvider.tsx`, and `apps/frontend/src/App.tsx`
- [ ] T066 [US4] Run the US4 backend, frontend, and browser tests and record session-invalidation validation in `specs/001-user-auth/quickstart.md`

**Checkpoint**: All four user stories function together and remain independently verifiable.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Validate the complete slice and synchronize generated/runtime documentation without adding new feature scope.

- [ ] T067 [P] Verify `apps/backend/GameRetrospective.Api` emits an OpenAPI document consistent with `specs/001-user-auth/contracts/openapi.yaml`
- [ ] T068 [P] Add a 50-concurrent-request LocalDB acceptance test for duplicate prevention and throttle consistency in `apps/backend/GameRetrospective.Api.Tests/Integration/AuthConcurrencyTests.cs`
- [ ] T069 [P] Add automated audit-secret scanning assertions covering every authentication event in `apps/backend/GameRetrospective.Api.Tests/Integration/SecurityAuditTests.cs`
- [ ] T070 Run `dotnet test apps/backend/GameRetrospective.slnx`, frontend lint/tests/build, and Playwright from `apps/frontend/package.json`
- [ ] T071 Execute every scenario in `specs/001-user-auth/quickstart.md` and update expected commands or outcomes that differ from the delivered implementation
- [ ] T072 Update `README.md` and `AGENTS.md` with the final `apps/backend` and `apps/frontend` purpose, LocalDB prerequisites, and validation commands
- [ ] T073 Recheck the delivered feature against `specs/001-user-auth/spec.md`, `specs/001-user-auth/checklists/requirements.md`, and the Constitution Check in `specs/001-user-auth/plan.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: Starts immediately and normalizes the existing scaffolds.
- **Foundational (Phase 2)**: Depends on Setup and blocks all user stories.
- **US1 Registration (Phase 3)**: Starts after Foundational and produces the MVP.
- **US2 Login/Logout (Phase 4)**: Starts after US1 because it extends the shared account service and uses a registered account, although its tests seed their own users.
- **US3 Profile (Phase 5)**: Starts after US2 because it requires stable authenticated-session behavior.
- **US4 Password Change (Phase 6)**: Starts after US3 because it uses the profile boundary and complete login/session behavior.
- **Polish (Phase 7)**: Starts after all selected user stories are complete.

### User Story Dependency Graph

```text
Setup -> Foundation -> US1 Registration (MVP) -> US2 Login/Logout -> US3 Profile -> US4 Password Change -> Polish
```

### Within Each User Story

1. Write backend integration/unit tests and confirm missing behavior is detected.
2. Implement models/contracts before services.
3. Implement services before thin controller endpoints.
4. Write frontend interaction and browser tests before the corresponding UI behavior.
5. Implement focused pages/client integration.
6. Run the narrow story validation and update the quickstart result before advancing.

## Parallel Opportunities

### Setup and Foundation

- T002, T005, and T007 can run while the backend scaffold/solution work proceeds.
- T009, T010, T015, and T019 affect separate files after their prerequisites exist; T020 follows T019 because both edit `apps/frontend/vite.config.ts`.

### User Story 1

```text
T023 Registration integration tests
T024 Registration service tests
T025 Registration page tests
T026 Registration browser test
T027 Registration contract models
T030 Registration page
T031 Dashboard page
```

### User Story 2

```text
T034 Login/logout integration tests
T035 Throttle/time integration tests
T036 Throttle unit tests
T037 Login page tests
T038 Login browser tests
T039 LoginThrottle model
T043 Login contract models
T045 Login page
```

### User Story 3

```text
T049 Profile integration tests
T050 Profile page tests
T051 Profile browser tests
T054 Profile page
```

### User Story 4

```text
T057 Password integration tests
T058 Password service tests
T059 Password page tests
T060 Password browser tests
T061 Password contract model
T064 Password page
```

## Implementation Strategy

### MVP First

1. Complete Setup and Foundational phases.
2. Complete US1 registration from failing tests through automatic dashboard navigation.
3. Stop and validate US1 independently before starting login/logout.
4. Demo the MVP: a visitor becomes an authenticated Author but cannot self-assign Admin.

### Incremental Delivery

1. **US1**: Register Author -> automatic sign-in -> dashboard.
2. **US2**: Add explicit login/logout, throttling, expiry, and generic failures.
3. **US3**: Add safe own-profile access.
4. **US4**: Add secure password change and session invalidation.
5. **Polish**: Run complete security, concurrency, contract, documentation, and quickstart validation.

## Notes

- Backend authorization is authoritative; React route guards only improve user experience.
- Never log request bodies, passwords, cookies, antiforgery values, or raw unknown email identifiers.
- Keep controllers limited to HTTP binding/status mapping and keep asynchronous business/persistence work in focused services.
- Do not introduce JWTs, generic repositories, a separate session table, email verification, recovery, profile editing, or admin moderation in this feature.
- Mark each task `[x]` only after its listed validation passes.
