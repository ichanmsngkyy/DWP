# Backend Task Board

This is the visible backend-first work queue. Frontend work is intentionally paused until the Game
and Retrospective backend contracts are implemented and validated.

## Authentication Backend

- [x] Registration creates Author accounts and signs users in
- [x] Login/logout uses secure cookies, antiforgery, throttling, and audit events
- [x] Profile returns only the authenticated user's safe fields
- [x] Password change invalidates other sessions and refreshes the current session
- [x] SQL Server LocalDB migrations and 26 backend tests pass

## Games Backend

- [ ] BE-G001 Confirm the Game fields, validation rules, and deletion behavior in `docs/backend-tasks.md`
- [ ] BE-G002 Write Game model and database constraint tests in `dotnet-backend/dotnet-backend.Tests/Integration/GameModelTests.cs`
- [ ] BE-G003 Create the Game entity in `dotnet-backend/dotnet-backend/Models/Game.cs`
- [ ] BE-G004 Map Game constraints and indexes in `dotnet-backend/dotnet-backend/Data/ApplicationDbContext.cs`
- [ ] BE-G005 Add the Game SQL Server migration in `dotnet-backend/dotnet-backend/Data/Migrations/`
- [ ] BE-G006 Define Game request/response contracts in `dotnet-backend/dotnet-backend/Contracts/Games/`
- [ ] BE-G007 Implement asynchronous Game business logic in `dotnet-backend/dotnet-backend/Services/Games/GameService.cs`
- [ ] BE-G008 Add thin Game endpoints in `dotnet-backend/dotnet-backend/Controllers/GamesController.cs`
- [ ] BE-G009 Require Admin for create/update/delete while allowing the chosen read policy in `dotnet-backend/dotnet-backend/Controllers/GamesController.cs`
- [ ] BE-G010 Run all backend tests and validate the Game contract from `dotnet-backend/dotnet-backend/dotnet-backend.slnx`

## Retrospectives Backend

- [ ] BE-R001 Confirm Retrospective fields, draft/published/unpublished transitions, and moderation behavior in `docs/backend-tasks.md`
- [ ] BE-R002 Write ownership, lifecycle, relationship, and authorization tests in `dotnet-backend/dotnet-backend.Tests/Integration/RetrospectiveTests.cs`
- [ ] BE-R003 Create the Retrospective entity and status enum in `dotnet-backend/dotnet-backend/Models/Retrospective.cs`
- [ ] BE-R004 Map required Game and Author relationships with safe delete behavior in `dotnet-backend/dotnet-backend/Data/ApplicationDbContext.cs`
- [ ] BE-R005 Add the Retrospective SQL Server migration in `dotnet-backend/dotnet-backend/Data/Migrations/`
- [ ] BE-R006 Define Retrospective request/response contracts in `dotnet-backend/dotnet-backend/Contracts/Retrospectives/`
- [ ] BE-R007 Implement author create/edit/publish rules in `dotnet-backend/dotnet-backend/Services/Retrospectives/RetrospectiveService.cs`
- [ ] BE-R008 Implement Admin unpublish/remove behavior with a required reason in `dotnet-backend/dotnet-backend/Services/Retrospectives/RetrospectiveService.cs`
- [ ] BE-R009 Add thin Retrospective endpoints in `dotnet-backend/dotnet-backend/Controllers/RetrospectivesController.cs`
- [ ] BE-R010 Run all backend tests and validate the Retrospective contract from `dotnet-backend/dotnet-backend/dotnet-backend.slnx`

## Frontend Hold

- [ ] Do not start Game or Retrospective frontend work until all Games and Retrospectives backend
  tasks above pass and their API contracts are reviewed.
