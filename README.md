# Task Management

A web app for planning which team members are available on which dates.

- **Scheduler:** one calendar per team. PMs and Leads assign people to days, record days off, and fill a whole month with one fair plan that they can check before saving. Members see who is on which day.
- **My Calendar:** everyone's own, with reminders and notes that nobody else can open, and their days from the Scheduler.
- **Teams, Holidays, Users, Roles, System Config and Audit log** support it.

| | |
|---|---|
| Front end | React 19, TypeScript, Vite, TanStack Query, plain CSS (`frontend/`) |
| API | ASP.NET Core on .NET 10, Clean Architecture, EF Core (`backend/`) |
| Database | PostgreSQL 17 |

## First-time setup

You need the .NET 10 SDK, Node 22 or later, and a PostgreSQL 17 server.

1. Store the database login, a signing key and the first Superadmin password in .NET user secrets (outside this folder, never in git):

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts/set-local-secrets.ps1
   ```

2. Install the front end's packages:

   ```powershell
   npm --prefix frontend install
   ```

The database and its tables are created when the API first starts. So is the first Superadmin account, with the username and password you chose.

## Running it

In two terminals:

```powershell
dotnet run --project backend/src/TaskManagement.Api
```

```powershell
npm --prefix frontend run dev
```

Then open <http://localhost:5174>. The API listens on port 5081.

**First steps:** add users, create a team with leads and members, add the usual holidays for the year, then open Scheduler and choose `Auto-assign`.

## Checking a change

```powershell
dotnet test backend/TaskManagement.slnx
```

```powershell
npm --prefix frontend test
```

`npm --prefix frontend run lint` and `npm --prefix frontend run build` must pass too. The API tests need the PostgreSQL server: they use the login from user secrets, and create and drop their own `tm_test_...` databases. They never touch `task_management`.

## More

- [Handoff](docs/HANDOFF.md): where the project stands and what is easy to get wrong. Start here if you are new
- [How the back end is organised](docs/architecture/backend.md)
- [How the front end is organised](docs/architecture/frontend.md)
- [Manual test plan](docs/testing/manual-test-plan.md)
- [What it does and why](docs/superpowers/specs/2026-12-25-team-calendar-design.md), and [Scheduler and My Calendar](docs/superpowers/specs/2026-12-26-scheduler-and-my-calendar-design.md)
