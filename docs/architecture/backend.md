# Back-end architecture

Clean Architecture: four projects, with dependencies pointing inward only. `Architecture.Tests` fails when one points the wrong way.

```
Api  ->  Infrastructure  ->  Application  ->  Domain
```

| Project | Holds |
|---|---|
| `TaskManagement.Domain` | Entities, value rules, the permission and setting registries, and the auto-assign planner. No packages |
| `TaskManagement.Application` | One class per use case with `ExecuteAsync`, returning `Result<T>`. Uses EF Core through `IAppDbContext`, with no provider and no ASP.NET types |
| `TaskManagement.Infrastructure` | EF Core with PostgreSQL, Identity, JWT, migrations, the first Superadmin account |
| `TaskManagement.Api` | `Program.cs`, thin minimal-API endpoints, HTTP helpers |

## Rules every change follows

- **Permissions.** `Domain/Auth/Permissions.cs` lists them, in menu order. Endpoints ask for one with `RequirePermission`. Grants are read live, so a change on the Roles screen applies at once. System Config and Roles belong to the SuperAdmin only, and Users to PM and SuperAdmin, whatever is stored.
- **Teams.** Calendar use cases go through `TeamAccess`. A team the caller may not see answers 404. Managing needs `calendar_manage` and either `all_teams` or being a lead of that team.
- **Audit.** Every change writes an audit entry in the same save as the change. A test fails when a new write route has none. The exceptions are named there: what someone has read, and My Calendar, which is private.
- **Errors** are problem details. Validation errors are keyed by field (400), refusals explain themselves in `title` (403, 409).
- **"Are you sure?"** A change that would also remove assignments answers 409 with `needsConfirmation: true` and the `dates`. The client repeats it with `confirm: true`.
- **The Scheduler** was first called Calendar. What people see has the new name, and so do its settings. The namespace, `/api/calendar`, the permission keys and the stored audit area keep the old one.
- **Dates** are Philippine calendar days (`DateOnly`, sent as `yyyy-MM-dd`). Times are stored in UTC.
- **Settings.** `Domain/Settings/SettingDefinitions.cs` holds each built-in setting with its default and range. Code reads settings through it and never uses a constant instead.

## Auto-assign

- `Domain/Calendar/AutoAssignPlanner.cs` is a pure function: people, days and history in, a plan out. The same input always gives the same plan. The rules are in section 5 of the [spec](../superpowers/specs/2026-12-25-team-calendar-design.md), and `AutoAssignPlannerTests` checks them, including on random months.
- `AutoAssignBuilder` gathers its input from the database.
- The preview returns a **fingerprint** of the plan. Saving locks the team's row, works the plan out again and compares fingerprints. If they differ, nothing is saved and the client shows the new plan. So what is saved is always what was on screen.
- Names moved on the plan travel beside the fingerprint and are applied after the check, by `MovedDays`. `MovePeople` uses the same class for a saved calendar, so both have the same rules. `MoveNotes` does the same for the note each move leaves.
- Every change to a team's days takes the same row lock, so two people saving at once cannot both win.

## My Calendar

- `CalendarEntries` holds reminders and notes. Every use case looks an entry up by its id **and** the caller, so someone else's answers 404, for any role.
- A repeating reminder is one row. `Domain/MyCalendar/Recurrence.cs` works out its dates; a date deleted alone is a row in `CalendarEntrySkips`.

## Notifications

- They are worked out on every request, by `NotificationFeed` for empty months and `ReminderFeed` for a person's own reminders, and never stored, so there is no background job. Only what a person has read is stored (`NotificationReads`, and `ReminderReads` per date).
- `GetNotifications` also deletes the read marks of months that are no longer listed, for everyone, so the same month emptied later is unread again.
- The calls that mark as read are exempt from the audit rule: they change a person's own screen, not the business data.

## Adding a feature

1. Entity and rules in Domain; its table in Infrastructure, then a migration:

   ```powershell
   dotnet ef migrations add <Name> --project backend/src/TaskManagement.Infrastructure --startup-project backend/src/TaskManagement.Api
   ```

2. A use case class in Application, registered in `DependencyInjection.cs`.
3. A thin endpoint in Api, with `RequirePermission`.
4. A new module also needs a line in `Permissions.All`, and default grants in its migration.

In development, migrations are applied when the API starts (`Database:MigrateOnStartup`). Elsewhere that is off unless it is set.

## Tests

| Project | Checks |
|---|---|
| `Application.Tests` | The planner and use case rules, without a database |
| `Api.Tests` | Real HTTP requests against a throwaway PostgreSQL database per test class (`tm_test_...`, dropped afterwards) |
| `Architecture.Tests` | The dependency rule, and that every use case that changes data writes an audit entry |
