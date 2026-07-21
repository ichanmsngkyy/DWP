# Quickstart Validation: User Registration and Login

This guide validates the completed authentication slice in the original user-provided
`dotnet-backend/dotnet-backend` and `react-frontend` scaffolds.

## Prerequisites

- .NET 8 SDK on the latest available servicing patch
- SQL Server Express LocalDB with the `ProjectModels` instance available
- Node.js 24 and npm
- HTTPS development certificate trusted with `dotnet dev-certs https --trust`
- No production credentials or Admin passwords stored in tracked configuration

See [data-model.md](data-model.md) for persistence rules and
[contracts/openapi.yaml](contracts/openapi.yaml) for the HTTP contract.

## Restore and initialize the backend

```powershell
sqllocaldb info "ProjectModels"
$env:ConnectionStrings__ApplicationDb = "Server=(localdb)\ProjectModels;Database=GameRetrospectiveDb;Trusted_Connection=True;TrustServerCertificate=True"
dotnet restore "dotnet-backend/dotnet-backend/dotnet-backend.slnx"
dotnet ef database update --project "dotnet-backend/dotnet-backend" --startup-project "dotnet-backend/dotnet-backend"
dotnet run --project "dotnet-backend/dotnet-backend" --launch-profile https
```

Expected result:

- The API starts on its configured HTTPS development address.
- SQL Server LocalDB contains Identity, role, login-throttle, and security-audit tables in
  `GameRetrospectiveDb`.
- `Author` and `Admin` roles exist; no public request was used to create them.
- OpenAPI is available only in the development environment.

## Restore and run the frontend

In a second terminal:

```powershell
npm install --prefix "react-frontend"
npm run dev --prefix "react-frontend"
```

The Vite development proxy must send `/api` requests to the backend HTTPS address so browser cookie
and antiforgery behavior remains same-origin.

## Run automated validation

```powershell
dotnet test "dotnet-backend/dotnet-backend/dotnet-backend.slnx"
npm run lint --prefix "react-frontend"
npm run test --prefix "react-frontend" -- --run
npm run build --prefix "react-frontend"
npm run test:e2e --prefix "react-frontend"
```

Expected result: every command exits successfully. Time-based tests use the controllable application
clock and do not wait 15 or 30 real minutes.

## Validate the primary journeys

### 1. Registration and automatic login

1. Open registration using only the keyboard.
2. Enter a unique email, display name, and valid matching password.
3. Submit once, then repeat quickly in the duplicate-request test.
4. Confirm exactly one Author account exists and the browser opens the protected dashboard.
5. Confirm the response/profile contains no credential fields.

### 2. Privilege boundary

1. Submit a direct registration request containing an extra Admin/role property.
2. Confirm the account is still only an Author or the unknown property is rejected.
3. Confirm an Author receives `403` from a protected Admin test endpoint or policy test.

### 3. Login, throttling, and expiry

1. Sign out and confirm the profile returns `401`.
2. Sign in with the correct email/password and confirm the profile loads.
3. Attempt five invalid passwords within the controlled 15-minute window.
4. Confirm further attempts receive the same generic public authentication failure for known and
   unknown identifiers while the private audit outcome records blocking.
5. Advance the test clock past the block and confirm valid login succeeds.
6. Advance an authenticated session through 30 minutes without API activity and confirm profile
   access requires login again.

### 4. Own-profile authorization

1. Sign in as Author A and open the profile.
2. Confirm only Author A's display name, email, and role appear.
3. Attempt to provide Author B's identifier through the URL or request and confirm it cannot change
   the returned profile.

### 5. Password change and session invalidation

1. Sign in to the same account in two isolated browser contexts.
2. In the first context, change the password using the current password.
3. Confirm the first context remains authenticated.
4. Confirm the second context receives `401` on its next protected request.
5. Sign out; confirm the old password fails and the new password succeeds.

### 6. Antiforgery and secret redaction

1. Send each unsafe request without `X-XSRF-TOKEN`, then with an invalid token.
2. Confirm both attempts fail before account data changes.
3. Inspect application logs and security audit events created by failed and successful journeys.
4. Confirm no password, hash, cookie, antiforgery token, or full request body appears.

## Completion signal

The slice is ready only when automated commands pass, all six journeys match the expected outcomes,
the requirements checklist remains complete, and the Constitution Check in [plan.md](plan.md) still
passes after implementation.

## Validation record

- 2026-07-21 US1 registration MVP: backend suite passed 8/8 tests; frontend suite passed 6/6 tests;
  ESLint and production build passed; Playwright registration and automatic-dashboard journey passed.
- 2026-07-21 US2 login/logout: backend suite passed 18/18 tests; frontend suite passed 16/16 tests;
  ESLint and production build passed; all four registration, login/logout, generic-failure, and
  session-expiry Playwright journeys passed with the backend and frontend running together.
