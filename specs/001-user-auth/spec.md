# Feature Specification: User Registration and Login

**Feature Branch**: Not created (no `before_specify` branch hook configured)

**Created**: 2026-07-21

**Status**: Draft

**Input**: User description: "Create user registration and login for the Game Retrospective
website. Users register as authors, log in securely, access their profile, and change their password.
Admin is a protected role assigned by the system, not selected during registration."

## Clarifications

### Session 2026-07-21

- Q: How long should a signed-in user remain authenticated without activity? → A: 30 minutes.
- Q: What should happen immediately after successful registration? → A: Automatically sign in and
  open the dashboard.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Register an Author Account (Priority: P1)

A new visitor creates an account with a display name, email address, and password. The account is
created with the Author role, the visitor is signed in, and the dashboard opens so protected author
features are immediately available.

**Why this priority**: Registration creates the user identity required by every later author journey.

**Independent Test**: A visitor can submit valid registration details and arrive at the dashboard in
an authenticated Author session without completing a separate login step.

**Acceptance Scenarios**:

1. **Given** a visitor whose email is not registered, **When** they provide a valid display name,
   email, password, and matching password confirmation, **Then** an active Author account is created,
   the user is signed in, and the dashboard opens.
2. **Given** a visitor registering an account, **When** they attempt to select or submit the Admin
   role, **Then** the request is rejected or ignored and no Admin privileges are granted.
3. **Given** an email that is already registered, **When** a visitor submits it again, **Then** no
   duplicate account is created and the visitor receives a clear, non-sensitive error.
4. **Given** invalid or incomplete registration details, **When** the visitor submits the form,
   **Then** no account is created and each correctable field has understandable feedback.

---

### User Story 2 - Log In and Log Out Securely (Priority: P2)

A registered Author or Admin signs in with their email and password, accesses protected areas, and
can end their authenticated session when finished.

**Why this priority**: Authentication is required before profile access and all future protected
author or admin actions.

**Independent Test**: A registered user can sign in with valid credentials, access one protected
area, sign out, and confirm that the protected area is no longer accessible.

**Acceptance Scenarios**:

1. **Given** an active registered user, **When** they submit the correct email and password, **Then**
   they are signed in and can access authorized areas.
2. **Given** incorrect credentials, **When** a visitor attempts to sign in, **Then** access is denied
   with a generic message that does not reveal whether the email exists.
3. **Given** a signed-in user, **When** they sign out, **Then** their session ends and protected areas
   require authentication again.
4. **Given** five unsuccessful sign-in attempts for the same account within 15 minutes, **When**
   another attempt occurs during that window, **Then** sign-in is temporarily blocked until the
   15-minute window expires and the security event is recorded.

---

### User Story 3 - View My Profile (Priority: P3)

A signed-in user opens their profile to see their display name, email address, and assigned role.

**Why this priority**: Profile access confirms the user's identity and role, but depends on working
registration and login.

**Independent Test**: A signed-in user can open their profile and see only their own account details;
an unauthenticated visitor cannot access the profile.

**Acceptance Scenarios**:

1. **Given** a signed-in user, **When** they open their profile, **Then** their display name, email,
   and current role are shown without exposing credential data.
2. **Given** an unauthenticated visitor, **When** they attempt to open a profile, **Then** access is
   denied and they are directed to sign in.
3. **Given** a signed-in Author, **When** they view their profile, **Then** they cannot change their
   role to Admin.

---

### User Story 4 - Change My Password (Priority: P4)

A signed-in user changes their password by confirming the current password and entering a valid new
password twice.

**Why this priority**: Password maintenance protects an existing account but is useful only after
authentication is available.

**Independent Test**: A signed-in user changes their password, signs out, fails to sign in with the
old password, and succeeds with the new password.

**Acceptance Scenarios**:

1. **Given** a signed-in user who provides the correct current password and a valid matching new
   password, **When** they confirm the change, **Then** the password is updated and a confirmation is
   shown.
2. **Given** an incorrect current password, **When** a user requests a password change, **Then** the
   password remains unchanged and the request is denied without exposing credential details.
3. **Given** a new password that is invalid, matches the current password, or does not match its
   confirmation, **When** the request is submitted, **Then** the password remains unchanged and clear
   corrective feedback is shown.
4. **Given** a successful password change, **When** the user next signs in, **Then** the old password
   fails and the new password succeeds.

### Edge Cases

- Email comparison treats casing and surrounding spaces consistently so equivalent addresses cannot
  create duplicate accounts.
- Registration submitted twice because of repeated clicks or a slow connection creates at most one
  account.
- An expired or ended session cannot view a profile or change a password.
- A user cannot view another user's profile by changing a link or identifier.
- A public registration request containing extra role or privilege data cannot create an Admin.
- Passwords containing spaces or non-ASCII characters are handled consistently without silently
  changing what the user entered.
- Temporary sign-in blocking does not reveal whether an account exists.
- If a request fails unexpectedly, entered passwords are cleared and are never included in logs or
  error details.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The system MUST allow a visitor to register with a display name, email address,
  password, and matching password confirmation.
- **FR-002**: The system MUST require a display name from 2 to 50 characters and a syntactically valid
  email address.
- **FR-003**: The system MUST require passwords to contain at least 12 characters, including at least
  one uppercase letter, one lowercase letter, one number, and one non-alphanumeric character.
- **FR-004**: The system MUST prevent more than one account from using the same normalized email
  address.
- **FR-005**: Every account created through public registration MUST receive the Author role,
  regardless of any additional role or privilege data supplied by the registrant.
- **FR-006**: The system MUST NOT permit users to assign or change their own role.
- **FR-007**: The system MUST allow active Authors and Admins to sign in with their email and
  password.
- **FR-008**: Failed sign-in responses MUST NOT disclose whether an email address is registered.
- **FR-009**: The system MUST temporarily block sign-in after five unsuccessful attempts for the same
  account within 15 minutes, and MUST allow attempts again after that window expires.
- **FR-010**: The system MUST allow a signed-in user to sign out and MUST prevent reuse of the ended
  session for protected actions.
- **FR-011**: The system MUST require authentication for profile and password-change operations.
- **FR-012**: A signed-in user MUST be able to view only their own display name, email address, and
  assigned role through the profile journey.
- **FR-013**: Profile responses and displays MUST NOT expose passwords, password representations, or
  other credential secrets.
- **FR-014**: A signed-in user MUST be able to change their password by providing the correct current
  password and a valid, matching new password and confirmation.
- **FR-015**: The new password MUST differ from the current password and MUST meet the registration
  password rules.
- **FR-016**: After a successful password change, the old password MUST no longer authenticate the
  user.
- **FR-017**: The system MUST record successful registration, successful and failed sign-in,
  temporary sign-in blocking, sign-out, and password-change events without recording passwords.
- **FR-018**: Registration, login, profile, and password-change journeys MUST provide clear success,
  validation, unauthorized, blocked, and unexpected-error outcomes.
- **FR-019**: An authenticated session MUST expire after 30 consecutive minutes without user
  activity, after which protected actions require the user to sign in again.
- **FR-020**: Successful public registration MUST immediately begin an authenticated Author session
  and take the new user to the dashboard without requiring a separate login.

### Cross-Cutting Requirements *(mandatory)*

- **Actors and Ownership**: Visitors may register and sign in. Authors and Admins may view only their
  own profile and change only their own password. Public registration always creates an Author.
  Admin-role assignment is restricted to a trusted administrative process outside this feature.
- **Lifecycle Rules**: A registered account begins active. Successful login begins an authenticated
  session; sign-out or 30 consecutive minutes of inactivity ends that session. A successful password
  change ends all other existing sessions for that user while allowing the current password-change
  session to continue. Account suspension, removal, and password recovery are outside this feature.
- **Security and Privacy**: Permission checks MUST be authoritative and independent of visible client
  controls. Readable passwords MUST never be stored, returned, logged, or displayed. Authentication
  errors MUST minimize account-discovery information, and security events MUST be auditable without
  including credential secrets.
- **Accessibility and UI States**: All forms and profile controls MUST be usable by keyboard, have
  associated labels, preserve visible focus, and communicate validation and status without relying on
  color alone. Loading, success, invalid-input, unauthorized, blocked, and unexpected-error states
  MUST be defined for each affected journey.
- **Required Test Coverage**: Repeatable tests MUST cover Author-only public registration, attempted
  Admin assignment, duplicate email handling, valid and invalid login, temporary blocking, sign-out,
  own-profile authorization, password changes, session invalidation, input validation, and the
  loading/error/accessibility states of each critical user journey.

### Key Entities *(include if feature involves data)*

- **User**: A person's account, identified by a unique email and containing a display name, protected
  credential information, assigned role, active status, failed-sign-in tracking, and creation/update
  timestamps. The user owns their profile and password but does not own role assignment.
- **Authentication Session**: A time-bounded authenticated relationship for one user. It begins after
  successful login and becomes unusable after sign-out, expiration, or required invalidation.
- **Security Audit Event**: A timestamped record of an authentication-sensitive action, its outcome,
  the affected user when known, and sufficient request context for review without credential secrets.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: At least 95% of first-time users can complete valid registration in under two minutes
  without assistance.
- **SC-002**: At least 95% of registered users can sign in with valid credentials and reach a
  protected area in under 15 seconds.
- **SC-003**: In acceptance testing, 100% of public registrations create Author accounts and 100% of
  attempts to self-assign Admin privileges fail.
- **SC-004**: In acceptance testing, unauthenticated users and users targeting another account are
  denied profile and password-change access in every tested case.
- **SC-005**: At least 95% of signed-in users can locate and understand their display name, email, and
  role on the profile on their first attempt.
- **SC-006**: At least 95% of signed-in users can complete a valid password change in under one minute;
  the old password fails and the new password succeeds in every successful-change test.
- **SC-007**: All registration, login, profile, and password-change controls can be completed using
  only a keyboard, with every validation message associated with the relevant field.
- **SC-008**: No tested success response, error response, profile display, or audit event contains a
  readable password or credential secret.

## Assumptions

- Users authenticate with email and password; third-party sign-in is outside this feature.
- Email verification and forgotten-password recovery will be specified as later features.
- Public registration is open to visitors and does not require admin approval.
- Successful registration signs the new Author in automatically; defining dashboard content is
  outside this feature.
- Admin accounts are provisioned or promoted through a trusted process outside public registration.
- Profile access is read-only in this feature except for changing the password; editing display name
  or email will be specified separately.
- Sessions expire after 30 consecutive minutes of inactivity, and a successful password change
  invalidates other existing sessions for that user.
- Account suspension, deletion, and admin user moderation are outside this feature.
- Users access the website through a modern browser with a stable internet connection.
