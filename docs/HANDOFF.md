# Handoff

Last updated: 2026-12-28, after My Calendar was added and Calendar was renamed to Scheduler (commit `0ad1c9f`).

Start here if you are taking over this project. This page says where things stand and what is easy to get wrong. The details are in the documents it links to.

## Where it stands

- **Built and working:** Scheduler, My Calendar, the notification bell, Teams, Holidays, Users, Roles, System Config and Audit log.
- **In progress:** nothing. There is no half-finished work and no other branch.
- **Not deployed.** The app has only run on a developer's computer. See [Before it goes live](#before-it-goes-live).
- **Waiting for the owner:** they have not yet said how their own testing of My Calendar and the rename went.

## What it does

| Module | Address | Who can open it at first |
|---|---|---|
| Scheduler: who is assigned on which day, one schedule per team | `/scheduler` | SuperAdmin, PM, Lead, Member |
| My Calendar: a person's own reminders and notes, and their days from the Scheduler | `/my-calendar` | Everyone who can sign in |
| Teams | `/teams` | SuperAdmin, PM |
| Holidays | `/holidays` | SuperAdmin, PM |
| Users | `/users` | SuperAdmin, PM (cannot be given to another role) |
| System Config | `/system-config` | SuperAdmin only |
| Roles | `/roles` | SuperAdmin only |
| Audit log | `/audit` | SuperAdmin, PM |

- On the Scheduler, a Member only looks at their own team. A Lead changes the teams they are named as lead of. A PM and a SuperAdmin change every team.
- A SuperAdmin can change these grants on the Roles screen, except where the table says otherwise, and can add custom roles.
- The bell is for everyone. It shows a person's own reminders and, for those who manage a team, months in which nobody is assigned.

## Which document to trust

If two documents disagree, the one higher in this list is right. The code is always right.

1. This page
2. [Back-end](architecture/backend.md) and [front-end](architecture/frontend.md) architecture: how the code is organized and the rules a change must follow
3. [Scheduler and My Calendar design](superpowers/specs/2026-12-26-scheduler-and-my-calendar-design.md)
4. [Team calendar design](superpowers/specs/2026-12-25-team-calendar-design.md): still the reference for the auto-assign rules, days off, moving names, roles and accounts. Its header lists what changed later

The [first build plan](superpowers/plans/2026-12-25-team-calendar.md) is history only. Do not follow it.

The [README](../README.md) has setup and running. The [manual test plan](testing/manual-test-plan.md) has the steps to check by hand.

## Running it

Follow the README. In short: PostgreSQL 17, the .NET 10 SDK and Node 22 or later; run `scripts/set-local-secrets.ps1` once; then start the API (port 5081) and the front end (port 5174).

- Passwords and the signing key are in .NET user secrets (`task-management-api`), never in the repository. Each developer makes their own with the script.
- On Windows, stop the API before building the back end. A running API locks its files and the build fails.

## Checks

| Check | Command | Last result, 2026-12-28 |
|---|---|---|
| Back-end tests | `dotnet test backend/TaskManagement.slnx` | 611 passed (382 API, 208 application, 21 architecture) |
| Front-end tests | `npm --prefix frontend test` | 424 passed |
| Lint | `npm --prefix frontend run lint` | 0 errors, 3 known warnings about fast refresh |
| Types and build | `npm --prefix frontend run build` | Passed |

- The API tests need a running PostgreSQL server and take several minutes. If they fail with connection timeouts, the computer is usually busy: run them again when it is quiet.
- There is no CI. These checks only run when someone runs them.

## Easy to get wrong

- **Scheduler is called `calendar` in the code.** The folder, the namespace, `/api/calendar`, the permission keys (`calendar_view`, `calendar_manage`) and the stored audit area kept the old name on purpose. The code for My Calendar is `my-calendar` and `MyCalendar`.
- **Reminders and notes are private.** Every use case finds an entry by its id and its owner, so nobody else can open it, not even a SuperAdmin. They are never written to the audit log. They are stored as plain text, so someone with access to the database can read them.
- **Everything else that changes data must write an audit entry.** Tests fail when a new one does not. The exceptions are listed, with reasons, in `AuditGuardTests` and `AuditWriteRouteGuardTests`.
- **Dates are Philippine calendar days.** Use `PhilippineTime`, never the computer's own date. Times are stored in UTC.
- **Limits and thresholds are settings.** `SettingDefinitions` holds each one with its default and range, and code reads the value through `ISystemSettings`. Do not write the number in the code.
- **Notifications are not stored.** They are worked out on each request, and there is no background job for them. Only what a person has read is stored.
- **Dragging does not use the browser's own drag and drop.** That ended at once in one Chrome. `useDayDrag` follows the mouse instead.
- **A saved plan must be the plan that was on screen.** Auto-assign compares fingerprints and refuses to save when they differ. Keep that check.

## Known limits

- **A SuperAdmin password cannot be changed in the app.** Changing the user secret does not change it either: the secret is only used to create the account when that username does not exist yet. If the password is lost, set `Seed:SuperAdminUsername` to an unused name with a new password and restart the API: that creates another SuperAdmin.
- Nobody can change their own password. Someone who manages the account sets a new one under Users.
- Three wrong passwords in a row lock an account until a SuperAdmin unlocks it. A SuperAdmin's own lock ends after 15 minutes.
- A person belongs to one team at a time, and a SuperAdmin cannot be in a team.
- A reminder shows in the bell from the start of the day chosen in `Remind me` (on the day, or some days before). It does not ring at its time, and there are no emails.
- The bell reports months with nobody assigned, not single days that are short.
- Holidays announced each year, such as Eid'l Fitr, are added by hand.

Both design documents end with what was left out on purpose.

## Before it goes live

None of this exists yet, and none of it has been decided with the owner.

- **Hosting.** The API does not serve the front end. Both need to be on one address, with `/api` sent to the API.
- **HTTPS.** Sign-in sends a password and a token, and the app does not set up HTTPS itself.
- **Secrets.** Set `ConnectionStrings:Default`, `Jwt:Key` (32 characters or more), `Seed:SuperAdminUsername` and `Seed:SuperAdminPassword` on the server.
- **Database updates.** Migrations run by themselves only in development. Elsewhere, set `Database:MigrateOnStartup` to `true` or apply them before starting the API.
- **Behind a proxy.** Set `ForwardedHeaders:Enabled` to `true`, or the limit of 10 sign-in attempts a minute is shared by everyone. Do this only when the API cannot be reached around the proxy.
- **Backups and monitoring.** Neither is set up. `GET /api/health` says whether the API is running, but does not check the database.

## How work is done here

- **Keep this page up to date.** After each feature or bug fix, update it in the same commit wherever it would help the next person, including the "Last updated" line and the results in [Checks](#checks). If nothing here changed, leave it.
- The only branch is `master`. There are no pull requests: one person owns the project.
- Commit locally when the checks pass. Push only when the owner says so, each time.
- Describe a new feature to the owner and get a yes before building it. Larger ones get a short design in `docs/superpowers/specs`.
- The owner tests by hand, so say what to try and update the manual test plan.
- Screens: plain short labels, dialogs that need no scrolling where possible (wider, in columns), and everything must work at phone width.
- When a change makes another document wrong, correct that document in the same commit.

## On the owner's computer only

The local `task_management` database holds test data: 13 accounts whose usernames start with `test.`, 3 teams whose names start with `Test`, their schedule, and 6 holidays. The tool that added it is in `test-data/`, which Git ignores, so a fresh copy of the project has neither. The owner will say when to remove it.
