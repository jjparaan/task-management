# Team Calendar and System Modules Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A PM, Lead or Superadmin plans who is available on which dates, by hand or with a fair monthly auto-assign, on top of Users, Roles, System Config and Audit Log.

**Architecture:** Clean Architecture API (`Domain`, `Application`, `Infrastructure`, `Api`) and a React front end in vertical slices. The system modules are ported from Medical Depot. The fairness rules are one pure class in Domain; the server recomputes every plan before saving it.

**Tech Stack:** ASP.NET Core .NET 10, EF Core + PostgreSQL 17, ASP.NET Core Identity + JWT, xUnit; React 19 + TypeScript, Vite, TanStack Query, Sonner, plain CSS, Vitest.

**Spec:** `docs/superpowers/specs/2026-12-25-team-calendar-design.md`. Read it with every task. Also read the `system-module-standard` and `project-stack` skills (with `preferences.md`) before Tasks 1 to 5 and before any screen; they may have changed since this plan was written.

## Global Constraints

- `<MD>` below means `C:\Users\01PH1714.Jhuan.P\Documents\JJ\projects\medical_depot`: **read only**. "Port" means copy the named file, rename `MedicalDepot` to `TaskManagement`, and make the listed changes. Never copy its secrets, passwords, `appsettings.Development.json` values, demo data or shop features (catalogue, stock, sales, inquiries, purchasing, notifications, reports).
- Projects: `backend/src/TaskManagement.{Domain,Application,Infrastructure,Api}`, `backend/tests/TaskManagement.{Application,Api,Architecture}.Tests`, solution `backend/TaskManagement.slnx`.
- Ports: web 5174, API 5081. Database `task_management`. If a port is taken, choose the next free one; never stop a program you did not start.
- Latest stable patch of each package in the same major version as Medical Depot, NuGet versions pinned exactly. `dotnet list package --vulnerable --include-transitive` must be clean.
- Roles: `SuperAdmin`, `PM`, `Lead`, `Member`. Permission keys, in this order: `calendar_view`, `calendar_manage`, `all_teams`, `teams`, `holidays`, `users`, `system_config`, `roles`, `audit`.
- Settings: `calendar_members_per_day` 2 (1-50), `calendar_fairness_months` 3 (0-12), `calendar_leave_lowers_share` 0 (0-1), `calendar_max_months_ahead` 12 (1-24), `audit_page_size` 25 (1-100).
- Audit areas: `Calendar`, `Teams`, `Holidays`, `Users`, `Roles`, `Settings`, `SignIn`.
- Dates are Philippine calendar days (`DateOnly`), sent as `yyyy-MM-dd`; months as `yyyy-MM`. "Today" comes from `TimeProvider`, never `DateTime.Now`.
- Every write use case takes `IAuditLog`; app data and its entry commit in one `SaveChanges`.
- No password, key or connection string in any tracked file.
- TDD: write the failing test, see it fail, implement, see it pass. While working, run only the affected test classes; run the full suites at the end of each task, with the three back-end test projects and the front-end checks started at the same time.
- Work on branch `feature/team-calendar`, one or more small conventional commits per task, **local only**. Never push or merge: the user tests first.

---

### Task 1: Project skeleton

**Files:**
- Create: `.gitignore`, `README.md`, `global.json`, `docker-compose.yml` (database name only, password from the environment), `.config/dotnet-tools.json`, `.claude/launch.json` (`api` on 5081, `web` on 5174), `scripts/set-local-secrets.ps1`
- Create: the four source projects, three test projects and solution above, with references as in `<MD>/backend/src/*/*.csproj`
- Port: `Application/Common/{Result,ValidationErrors,Paging,Sorting,DbErrors}.cs`, `Api/Common/{ResultHttp,BadRequestExceptionHandler}.cs`, `Architecture.Tests/{DependencyRuleTests,Layers,TypeUsage}.cs`
- Create: `Application/Common/PhilippineTime.cs`: `static DateOnly Today(TimeProvider clock)`, `static readonly TimeSpan Offset` (+8), `static bool TryParseMonth(string? text, out DateOnly firstDay)`
- Create: `frontend/` with the configuration files of `<MD>/frontend` (package, TypeScript, Vite and ESLint), the slice allow-list replaced by this project's slices

**Produces:** `GET /api/health` returning 200; `npm run dev`, `lint`, `typecheck`, `test`, `build` all working.

- [ ] **Step 1:** Record the spec and this plan as the first commit on `master`, then create `feature/team-calendar`.
- [ ] **Step 2:** Write failing tests: `PhilippineTimeTests` (15:59:59 UTC is the same Philippine day, 16:00:00 UTC is the next; `2027-01` parses, `2027-13`, `2027-1`, blank and null do not) and the ported dependency rules.
- [ ] **Step 3:** Run `dotnet test backend/TaskManagement.slnx`. Expected: FAIL to compile (`PhilippineTime` missing).
- [ ] **Step 4:** Implement, then add `scripts/set-local-secrets.ps1`:

```powershell
# Stores this project's local passwords in .NET user secrets, outside the repository. Nothing is printed or kept in history.
$ErrorActionPreference = 'Stop'
$api = Join-Path $PSScriptRoot '..\backend\src\TaskManagement.Api'
function Read-Secret([string]$label) {
    $secure = Read-Host $label -AsSecureString
    [System.Net.NetworkCredential]::new('', $secure).Password
}
$port = Read-Host 'PostgreSQL port (press Enter for 5432)'
if (-not $port) { $port = '5432' }
$user = Read-Host 'PostgreSQL username (press Enter for postgres)'
if (-not $user) { $user = 'postgres' }
$database = Read-Secret 'PostgreSQL password'
$adminName = Read-Host 'Username for the first Superadmin'
$adminPassword = Read-Secret 'Password for the first Superadmin (8 or more characters)'
if ($adminPassword.Length -lt 8) { throw 'The Superadmin password needs at least 8 characters.' }
$bytes = New-Object byte[] 48
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$random.GetBytes($bytes)
$connection = New-Object System.Data.Common.DbConnectionStringBuilder
$connection['Host'] = 'localhost'; $connection['Port'] = $port; $connection['Database'] = 'task_management'
$connection['Username'] = $user; $connection['Password'] = $database
@{
    'ConnectionStrings:Default' = $connection.ConnectionString
    'Jwt:Key'                   = [Convert]::ToBase64String($bytes)
    'Seed:SuperAdminUsername'   = $adminName
    'Seed:SuperAdminPassword'   = $adminPassword
} | ConvertTo-Json | dotnet user-secrets set --project $api
Write-Host 'Saved. You can close this window.'
```

- [ ] **Step 5:** Run all back-end tests and the five npm scripts. Expected: PASS.
- [ ] **Step 6:** Commit `chore: project skeleton`.
- [ ] **Step 7 (user):** Ask the user to run `scripts/set-local-secrets.ps1` in a terminal. Never ask for the passwords in chat. Task 2 needs a working connection.

---

### Task 2: Data model, settings and audit writing

**Files:**
- Port: `Domain/Auth/{Permissions,Roles,RolePermission}.cs`, `Domain/Settings/*`, `Domain/Audit/AuditEntry.cs`, `Application/Abstractions/{IAuditLog,ISystemSettings,CurrentUser}.cs`, `Application/Audit/{AuditLog,AuditLogExtensions,AuditText,ChangeSet}.cs` (drop `Money`), `Infrastructure/Caching/SystemSettingsCache.cs`, `Infrastructure/Seeding/{SystemSettingsSeeder,DatabaseInitializer}.cs`, `Api/Common/HttpCurrentActor.cs`
- Create: `Domain/Teams/{Team,TeamLead,TeamMember}.cs`, `Domain/Calendar/{Assignment,DayOff,Holiday}.cs`
- Create: `Application/Abstractions/IAppDbContext.cs`, `Infrastructure/Persistence/AppDbContext.cs`, migration `Initial`
- Port tests: `AuditGuardTests` (exemption list starts empty), `AuditLogTests`, `AuditPersistenceTests`, `SettingDefinitionTests`, `ApiFactory`

**Interfaces, produced for every later task:**

```csharp
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin", PM = "PM", Lead = "Lead", Member = "Member";
    public static readonly string[] BuiltIn = [SuperAdmin, PM, Lead, Member];
}
// PermissionDefinition(Key, Label, Description, SuperAdminOnly = false, PmOrAbove = false): PmOrAbove replaces OwnerOrAbove.
// Reserved: users is PmOrAbove; system_config and roles are SuperAdminOnly.
public sealed class Team { public Guid Id; public string Name; public string NormalizedName; public bool IsArchived; public DateTimeOffset CreatedAt; }
public sealed class TeamLead { public Guid TeamId; public string UserId; }
public sealed class TeamMember { public string UserId; public Guid TeamId; public DateOnly JoinedOn; }
public enum AssignmentSource { Manual, Auto }
public sealed class Assignment { public Guid Id; public Guid TeamId; public string UserId; public DateOnly Date; public AssignmentSource Source; public DateTimeOffset CreatedAt; public string CreatedBy; }
public sealed class DayOff { public string UserId; public DateOnly Date; public DateTimeOffset CreatedAt; public string CreatedBy; }
public sealed class Holiday { public Guid Id; public DateOnly Date; public string Name; }
```

(All are ordinary `{ get; set; }` properties with defaults; shortened here.)

- `IAppDbContext` exposes a `DbSet` for each table above plus `SystemSettings`, `RolePermissions` and `AuditEntries`, with `SaveChangesAsync`, `BeginTransactionAsync` and `Task LockTeamAsync(Guid teamId, CancellationToken ct = default)`. The last is a `SELECT ... FOR NO KEY UPDATE` on the team row, modelled on `LockProductAsync` in `<MD>`. **Every write to a team's calendar or membership takes this lock first**; several teams are locked in ascending id order.
- Keys and indexes: `Teams.NormalizedName` unique; `TeamLeads (TeamId, UserId)`; `TeamMembers.UserId` as key; `Assignments (UserId, Date)` unique and `(TeamId, Date)` index; `DaysOff (UserId, Date)`; `Holidays.Date` unique. Audit indexes as in `<MD>`.
- `Initial` also inserts the default grants: PM gets `calendar_view`, `calendar_manage`, `all_teams`, `teams`, `holidays`, `users`, `audit`; Lead gets `calendar_view`, `calendar_manage`; Member gets `calendar_view`.
- `ApiFactory`: reads the connection from the environment variable `TM_TEST_PG`, else from the Api project's user secrets, and replaces the database with `tm_test_<guid>`, dropped afterwards. With neither, it fails with "Run scripts/set-local-secrets.ps1 first." It has no built-in password, and its seeded accounts use values generated for the run.

- [ ] **Step 1:** Write failing tests: a duplicate `(UserId, Date)` is refused by the database; so are a second team membership and a second holiday on one date; the default grants equal the lists above exactly; missing settings are seeded and an edited one is not overwritten; two transactions calling `LockTeamAsync` on one team run one after the other.
- [ ] **Step 2:** Run `dotnet test backend/tests/TaskManagement.Api.Tests --filter "ModelTests|AuditPersistenceTests"`. Expected: FAIL.
- [ ] **Step 3:** Port and implement, then create the migration with `dotnet ef migrations add Initial --project backend/src/TaskManagement.Infrastructure --startup-project backend/src/TaskManagement.Api`.
- [ ] **Step 4:** Run the three back-end test projects. Expected: PASS.
- [ ] **Step 5:** Commit `feat(api): data model, settings and audit writing`.

---

### Task 3: Sign-in, sessions and permissions

**Files:**
- Port: `Application/Auth/{Login,GetMe}.cs`, `Application/Abstractions/{IIdentityService,ITokenService,IPermissionStore}.cs`, `Infrastructure/Identity/*`, `Infrastructure/Caching/{PermissionCache,PermissionCacheRefresher}.cs`, `Api/Composition/JwtAuthentication.cs`, `Api/Common/{PermissionAuthorization,ClaimsPrincipalExtensions,RateLimiting,RateLimitPolicies}.cs`, `Api/Endpoints/AuthEndpoints.cs`
- Changes: `IdentitySeeder` seeds only the SuperAdmin; rate limiting keeps only the login policy; drop the `ReadsStoreInfo` policy
- Port tests: `AuthTests`, `PermissionCacheRecoveryTests`, the sign-in part of `AuditUsersRolesSignInTests`, `AuditWriteRouteGuardTests` (starting with `POST /api/auth/login`)

**Produces:** `POST /api/auth/login`, `GET /api/auth/me`, `RequirePermission(key)`, `ClaimsPrincipal.ToCurrentUser()`.

- [ ] **Step 1:** Port the tests and add: a stored `users` grant on Lead, Member or a custom role is ignored; a stored `roles` or `system_config` grant on PM is ignored; the third wrong password locks the account and a correct one then answers 403; usernames ignore case.
- [ ] **Step 2:** Run `dotnet test backend/tests/TaskManagement.Api.Tests --filter "AuthTests|PermissionCache|AuditSignIn"`. Expected: FAIL.
- [ ] **Step 3:** Port and implement. **Step 4:** Run the same filter, then the three projects. Expected: PASS.
- [ ] **Step 5:** Commit `feat(api): sign-in, sessions and live permissions`.

---

### Task 4: Users, Roles, System Config and Audit log API

**Files:**
- Port: `Application/{Users,Rbac,Settings}/*`, `Application/Audit/{AuditEntryDto,GetAuditFilters,ListAuditEntries}.cs`, `Api/Endpoints/{User,Role,SystemSetting,Audit}Endpoints.cs`
- Port tests: `UserManagementTests`, `UserTests`, `UserRolesApiTests`, `UserEscalationApiTests`, `RolesTests`, `RoleManagementTests`, `SystemSettingsTests`, `AuditReadTests`, `AuditUsersRolesSignInTests`, `RbacTests` and the matching unit tests

**Changes from Medical Depot, and only these:**
- `UserPolicy.AssignableRoles`: a SuperAdmin gets `PM`, `Lead`, `Member`, then custom roles by name. Anyone else gets `Lead` and `Member`, then custom roles, each only when `WithinAccess`. `SuperAdmin` is never offered.
- `UserPolicy.CanManage`: false for yourself and for SuperAdmin accounts; PM accounts only by a SuperAdmin; every other account only when its role is `WithinAccess`.
- `UpdateUser`: a SuperAdmin may also change a PM's role (Medical Depot keeps an Owner's role fixed).
- `UpdateRoleMatrix`: a role sent with `calendar_manage` is stored with `calendar_view` too.
- `ListAuditEntries` takes its default page size from `audit_page_size`.

- [ ] **Step 1:** Port the tests with the new role names and add one per change above, including: a PM creating a PM gets 400 on `role`; a PM editing another PM gets 403; a PM does not see SuperAdmin accounts; a Lead granted `audit` can no longer be managed by a PM who lacks it.
- [ ] **Step 2:** Run the ported classes by filter. Expected: FAIL.
- [ ] **Step 3:** Port and implement, and add the routes to `AuditWriteRouteGuardTests`.
- [ ] **Step 4:** Run the three projects. Expected: PASS.
- [ ] **Step 5:** Commit `feat(api): users, roles, system config and audit log`.

---

### Task 5: Front-end shell and system screens

**Files:**
- Port: `src/shared/**` (not `ProductPicker`; keep only fixtures this app uses), `src/app/{App,AppProviders}.tsx`, `src/app/layouts/{AdminLayout,AdminNavList}.tsx` (no notification bell, no public layout), `src/features/{auth,users,roles,settings,audit}/**` with their tests
- Changes: product name `Task Management`; routes `/login`, `/calendar`, `/teams`, `/holidays`, `/users`, `/roles`, `/system-config`, `/audit`; everyone lands on `/calendar`; `Administration` groups every module except Calendar; `OWNER` rules in the roles and users slices become `PM`

**Produces:** `modulePaths` in `features/auth/access.ts`, the only list of menu links; `useAuth().can(key)`; the shared `Modal`, `Field`, `FilterBar`, `SortableHeader`, `SortSelect`, `DatePicker` and `notify`.

- [ ] **Step 1:** Port the tests, adjust names and routes, and add: a Member sees only Calendar in the sidebar; a PM sees everything except Roles and System Config.
- [ ] **Step 2:** Run `npm --prefix frontend test`. Expected: FAIL.
- [ ] **Step 3:** Port and implement. `/calendar`, `/teams` and `/holidays` get their pages in Tasks 9 and 10; until then their links are not in `modulePaths`, and the landing page is the first permitted module.
- [ ] **Step 4:** Run `test`, `lint`, `typecheck` and `build` together. Expected: PASS.
- [ ] **Step 5:** Start both servers and sign in as the seeded SuperAdmin in the browser pane, at desktop and phone width. The user types the password. Check all four screens.
- [ ] **Step 6:** Commit `feat(web): shell, sign-in and system screens`.

---

### Task 6: Teams and holidays API

**Files:**
- Create: `Application/Teams/{ListTeams,CreateTeam,UpdateTeam,ArchiveTeam,RestoreTeam,TeamDtos,TeamRules}.cs`, `Application/Calendar/FutureAssignments.cs`, `Application/Holidays/{ListHolidays,CreateHoliday,UpdateHoliday,DeleteHoliday,GetUsualHolidays,AddHolidays,HolidayDtos}.cs`, `Domain/Calendar/UsualHolidays.cs`, `Api/Endpoints/{Team,Holiday}Endpoints.cs`
- Modify: `Application/Users/UpdateUser.cs`, `Application/Common/Result.cs`, `Api/Common/ResultHttp.cs`
- Test: `Application.Tests/Domain/UsualHolidaysTests.cs`, `Api.Tests/{TeamTests,HolidayTests,FutureAssignmentTests}.cs`

**Interfaces:**

```csharp
public record PersonDto(string Id, string Name, bool IsActive);
public record TeamDto(Guid Id, string Name, bool IsArchived, List<PersonDto> Leads, List<PersonDto> Members);
public record SaveTeamRequest(string? Name, List<string>? LeadIds, List<string>? MemberIds, bool Confirm = false);
public record HolidayDto(Guid Id, DateOnly Date, string Name);
public record SaveHolidayRequest(string? Date, string? Name);
public record UsualHolidayDto(DateOnly Date, string Name, bool AlreadyListed);
public record AddHolidaysRequest(List<SaveHolidayRequest>? Holidays);

public static class UsualHolidays { public static IReadOnlyList<(DateOnly Date, string Name)> For(int year); }

/// Assignments after today that a change would remove. Find reads; Remove marks them for deletion in the caller's SaveChanges.
public sealed class FutureAssignments(IAppDbContext db, TimeProvider clock)
{
    public Task<List<Assignment>> FindAsync(IReadOnlyCollection<string> userIds, Guid? teamId, CancellationToken ct = default);
    public void Remove(IEnumerable<Assignment> assignments);
}
// Result<T>.NeedsConfirmation(string message, IReadOnlyList<DateOnly> dates)
//   -> 409 problem with "needsConfirmation": true and "dates": [...]
```

**Rules:** `GET /api/admin/teams` also returns the active accounts that can be chosen, each with its current team. Adding someone who is in another team moves them (`JoinedOn` = today). `UpdateUserRequest` gains `bool Confirm = false`; deactivating an account with later assignments needs it. Archiving a team with members is a plain 409: "Move its members to another team first." Easter for `UsualHolidays` uses the anonymous Gregorian algorithm; National Heroes Day is the last Monday of August.

- [ ] **Step 1:** Write failing tests:
  - `UsualHolidays.For(2027)`: 14 entries, with Maundy Thursday on 2027-03-25, Good Friday on 2027-03-26 and National Heroes Day on 2027-08-30. For 2028, Good Friday is 2028-04-14.
  - Teams: name 2 to 60 characters and unique ignoring case; unknown or inactive people refused on `leadIds` and `memberIds`; several leads allowed; archive refused with members, then allowed; restore works.
  - Moving, removing or deactivating someone with assignments yesterday, today and tomorrow: 409 with `needsConfirmation` and only tomorrow's date; nothing changed; with `confirm` only tomorrow's is removed, and the entry names it.
  - Holidays: bad date, blank name and duplicate date refused on their field; a bulk add skips dates already listed and writes one audit entry; deleting a holiday leaves assignments alone.
  - 403 for Lead and Member on every route; 200 for PM and SuperAdmin.
- [ ] **Step 2:** Run by filter. Expected: FAIL. **Step 3:** Implement and extend the route guard. **Step 4:** Run the three projects. Expected: PASS.
- [ ] **Step 5:** Commit `feat(api): teams and holidays`.

---

### Task 7: The fairness planner

**Files:**
- Create: `backend/src/TaskManagement.Domain/Calendar/AutoAssignPlanner.cs`
- Test: `backend/tests/TaskManagement.Application.Tests/Domain/AutoAssignPlannerTests.cs`

**Produces:** `AutoAssignPlanner.Plan(PlannerInput) -> AutoAssignPlan`, `IsIncluded`, `IsSpecial`, `IsWeekend`.

- [ ] **Step 1:** Write the failing tests. The main one:

```csharp
[Fact]
public void Totals_and_special_days_never_differ_by_more_than_one()
{
    var random = new Random(7);
    foreach (var month in Enumerable.Range(0, 6).Select(new DateOnly(2027, 1, 1).AddMonths))
    for (var size = 1; size <= 12; size++)
    for (var need = 1; need <= Math.Min(size, 4); need++)
    foreach (var weekends in new[] { false, true })
    foreach (var holidays in new[] { false, true })
    {
        var listed = Enumerable.Range(0, random.Next(5)).Select(_ => month.AddDays(random.Next(28))).ToHashSet();
        var members = Enumerable.Range(0, size)
            .Select(i => new PlannerMember($"u{i:00}", new DateOnly(2026, 1, 1), new HashSet<DateOnly>(), random.Next(30), random.Next(9))).ToList();
        var plan = AutoAssignPlanner.Plan(new PlannerInput(
            month, new DateOnly(2026, 12, 25), need, weekends, holidays, LeaveLowersShare: false, listed, members, []));

        Assert.InRange(plan.Totals.Max(t => t.Days) - plan.Totals.Min(t => t.Days), 0, 1);
        Assert.InRange(plan.Totals.Max(t => t.SpecialDays) - plan.Totals.Min(t => t.SpecialDays), 0, 1);
        Assert.Empty(plan.ShortDays);
    }
}
```

  Then one test each, for January 2027 with New Year's Day listed, 2 people a day and today = 2026-12-25 unless stated:
  - 5 members get 8 days each. With one off on the 4th to the 15th they still get 8 each, and none of that person's days are on a day off.
  - The same with `LeaveLowersShare: true` gives 9, 5, 9, 9, 8.
  - 4 members planned to the 15th, a fifth joining on the 15th and today = the 15th: totals 9, 9, 9, 9, 4, and nothing added on or before the 15th.
  - 1 member and 2 needed: 20 short days, each `Assigned` 1 and `Needed` 2.
  - Planning again with the first plan as `Kept` adds nothing.
  - A kept hand-made assignment counts in its owner's total, and a day already over the number gets nobody.
  - A holiday on a Saturday is included only with both switches.
  - With 3 members, 1 a day and one extra day to give, it goes to the member with the lowest `RecentDays`.
  - The same input twice gives equal plans.
- [ ] **Step 2:** Run `dotnet test backend/tests/TaskManagement.Application.Tests --filter AutoAssignPlannerTests`. Expected: FAIL to compile.
- [ ] **Step 3:** Implement. This code was run over 14,400 generated months while the plan was written, with no difference above one day:

```csharp
namespace TaskManagement.Domain.Calendar;

/// <param name="RecentDays">Days assigned in the earlier months auto-assign looks back at; 0 when that is turned off.</param>
/// <param name="RecentSpecialDays">How many of those were weekends or holidays.</param>
public sealed record PlannerMember(
    string UserId, DateOnly JoinedOn, IReadOnlySet<DateOnly> DaysOff, int RecentDays = 0, int RecentSpecialDays = 0);

public sealed record PlannedAssignment(string UserId, DateOnly Date);
public sealed record PersonTotal(string UserId, int Days, int SpecialDays);
public sealed record ShortDay(DateOnly Date, int Assigned, int Needed);

/// <param name="Month">Any day of the month to plan.</param>
/// <param name="Kept">This month's assignments that stay, whoever they belong to.</param>
public sealed record PlannerInput(
    DateOnly Month, DateOnly Today, int MembersPerDay, bool IncludeWeekends, bool IncludeHolidays, bool LeaveLowersShare,
    IReadOnlySet<DateOnly> Holidays, IReadOnlyList<PlannerMember> Members, IReadOnlyList<PlannedAssignment> Kept);

public sealed record AutoAssignPlan(
    IReadOnlyList<PlannedAssignment> Added, IReadOnlyList<ShortDay> ShortDays, IReadOnlyList<PersonTotal> Totals);

/// <summary>
/// Shares a month's days evenly between a team's members. Pure: the same input always gives the same plan. Weekends and
/// holidays ("special" days) are shared out first and on their own count, so nobody collects them all. Only days after today are filled.
/// </summary>
public static class AutoAssignPlanner
{
    public static bool IsSpecial(DateOnly day, IReadOnlySet<DateOnly> holidays) => IsWeekend(day) || holidays.Contains(day);

    public static bool IsWeekend(DateOnly day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>A holiday that falls on a weekend needs both switches.</summary>
    public static bool IsIncluded(DateOnly day, PlannerInput input) =>
        (input.IncludeWeekends || !IsWeekend(day)) && (input.IncludeHolidays || !input.Holidays.Contains(day));

    public static AutoAssignPlan Plan(PlannerInput input)
    {
        var first = new DateOnly(input.Month.Year, input.Month.Month, 1);
        var included = Enumerable.Range(0, DateTime.DaysInMonth(first.Year, first.Month))
            .Select(first.AddDays).Where(day => IsIncluded(day, input)).ToList();
        var people = input.Members.Select(member => new Person(member, input, first, included)).ToList();
        var kept = input.Kept.ToLookup(a => a.Date, a => a.UserId);
        var added = new List<PlannedAssignment>();
        var shortDays = new List<ShortDay>();

        var open = included.Where(day => day > input.Today).ToList();
        foreach (var day in open.Where(d => IsSpecial(d, input.Holidays)).Concat(open.Where(d => !IsSpecial(d, input.Holidays))))
        {
            var special = IsSpecial(day, input.Holidays);
            var there = kept[day].ToHashSet();
            var free = people.Where(p => !there.Contains(p.Id) && !p.Member.DaysOff.Contains(day));
            var chosen = Rank(free, day, special).Take(Math.Max(0, input.MembersPerDay - there.Count)).ToList();
            foreach (var person in chosen)
            {
                person.Assign(day, special);
                added.Add(new PlannedAssignment(person.Id, day));
            }
            if (there.Count + chosen.Count < input.MembersPerDay)
                shortDays.Add(new ShortDay(day, there.Count + chosen.Count, input.MembersPerDay));
        }

        return new AutoAssignPlan(
            added.OrderBy(a => a.Date).ThenBy(a => a.UserId, StringComparer.Ordinal).ToList(),
            shortDays.OrderBy(d => d.Date).ToList(),
            people.OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => new PersonTotal(p.Id, p.Days, p.SpecialDays)).ToList());
    }

    private static IEnumerable<Person> Rank(IEnumerable<Person> free, DateOnly day, bool special) =>
        (special
            ? free.OrderBy(p => p.SpecialShare).ThenBy(p => p.Share).ThenBy(p => p.Member.RecentSpecialDays)
            : free.OrderBy(p => p.Share).ThenBy(p => p.Member.RecentDays))
        .ThenByDescending(p => p.GapFrom(day)).ThenBy(p => p.Id, StringComparer.Ordinal);

    private sealed class Person
    {
        private readonly List<DateOnly> _days;
        private readonly int _credit, _specialCredit;
        private readonly double _free = 1, _freeSpecial = 1;

        public Person(PlannerMember member, PlannerInput input, DateOnly first, List<DateOnly> included)
        {
            Member = member;
            _days = input.Kept.Where(a => a.UserId == member.UserId).Select(a => a.Date).ToList();
            SpecialDays = _days.Count(d => IsSpecial(d, input.Holidays));

            // Someone who joined during the month starts level with the team, so they are not given every remaining day.
            if (member.JoinedOn > first)
            {
                var team = input.Members.Where(m => m.JoinedOn <= first).Select(m => m.UserId).ToHashSet();
                var before = input.Kept.Where(a => a.Date < member.JoinedOn && team.Contains(a.UserId)).ToList();
                if (team.Count > 0)
                {
                    _credit = before.Count / team.Count;
                    _specialCredit = before.Count(a => IsSpecial(a.Date, input.Holidays)) / team.Count;
                }
            }

            if (!input.LeaveLowersShare) return;
            var free = included.Where(d => !member.DaysOff.Contains(d)).ToList();
            _free = Math.Max(1, free.Count);
            _freeSpecial = Math.Max(1, free.Count(d => IsSpecial(d, input.Holidays)));
        }

        public PlannerMember Member { get; }
        public string Id => Member.UserId;
        public int Days => _days.Count;
        public int SpecialDays { get; private set; }
        public double Share => (Days + _credit) / _free;
        public double SpecialShare => (SpecialDays + _specialCredit) / _freeSpecial;

        public int GapFrom(DateOnly day) =>
            _days.Count == 0 ? int.MaxValue : _days.Min(d => Math.Abs(d.DayNumber - day.DayNumber));

        public void Assign(DateOnly day, bool special)
        {
            _days.Add(day);
            if (special) SpecialDays++;
        }
    }
}
```

- [ ] **Step 4:** Run the same command. Expected: PASS. **Step 5:** Commit `feat(api): fairness planner`.

---

### Task 8: Calendar API

**Files:**
- Create: `Application/Calendar/{TeamAccess,CalendarDtos,GetCalendarTeams,GetCalendar,UpdateCalendarDay,AddDaysOff,RemoveDaysOff,GetAutoAssignPreview,AutoAssign,AutoAssignBuilder}.cs`, `Api/Endpoints/CalendarEndpoints.cs`
- Test: `Api.Tests/{CalendarReadTests,CalendarDayTests,DaysOffTests,AutoAssignTests,CalendarAccessTests}.cs`

**Interfaces:**

```csharp
public sealed class TeamAccess(IAppDbContext db, IPermissionStore permissions)
{
    /// Null when the caller may not see the team or it does not exist: answer 404 either way.
    public Task<TeamReach?> ForAsync(Guid teamId, CurrentUser caller);
    public Task<List<TeamReach>> AllAsync(CurrentUser caller);
}
public sealed record TeamReach(Team Team, bool CanManage);

public record CalendarTeamDto(Guid Id, string Name, bool CanManage);
public record CalendarPersonDto(string UserId, string Name, AssignmentSource Source);
public record CalendarDayDto(DateOnly Date, bool IsWeekend, string? Holiday, List<CalendarPersonDto> People, List<string>? DaysOff);
public record CalendarMemberDto(string UserId, string Name, bool IsActive, int Days, int SpecialDays);
public record CalendarDto(Guid TeamId, string TeamName, string Month, DateOnly Today, bool CanManage, int MembersPerDay,
    List<CalendarDayDto> Days, List<CalendarMemberDto> Members);

public record UpdateCalendarDayRequest(List<string>? UserIds, List<string>? ExpectedUserIds);
public record DaysOffRequest(string? UserId, string? From, string? To, bool Confirm = false);

public enum AutoAssignMode { FillEmpty, StartOver }
public record AutoAssignRequest(string? Month, bool IncludeWeekends, bool IncludeHolidays, AutoAssignMode Mode, string? Fingerprint = null);
public record PlannedPersonDto(DateOnly Date, string UserId, string Name);
public record AutoAssignPreviewDto(string Fingerprint, List<PlannedPersonDto> Added, List<PlannedPersonDto> Removed,
    List<ShortDay> ShortDays, List<CalendarMemberDto> Totals);
```

**Rules:**
- `TeamAccess`: with `all_teams`, every team that is not archived. Otherwise teams the caller leads and the one they belong to. `CanManage` needs `calendar_manage` **and** (`all_teams` or being a lead of that team). A member with `calendar_manage` who does not lead the team can only view it.
- `DaysOff` in `CalendarDayDto` holds user ids and is null when the caller cannot manage. `Members` lists active members, plus anyone else with an assignment that month.
- Every write takes `LockTeamAsync` inside a transaction, checks, saves with its audit entry, then commits. A unique violation answers 409.
- `UpdateCalendarDay`: 409 when the day's people differ from `ExpectedUserIds`; 400 on `userIds` for a non-member, an inactive account or someone off that day; people already there may stay even if they have since left the team; new ones are `Manual`. Days beyond `calendar_max_months_ahead` are refused.
- `AddDaysOff`: 1 to 90 days; the person must be a member of the team; assignments on those dates (today or later) need `Confirm`, while past assignments stay. `RemoveDaysOff` never restores assignments.
- `AutoAssignBuilder` loads the data and calls the planner once, for both preview and save. `FillEmpty` keeps every assignment of the month. `StartOver` removes those with `Source == Auto` and `Date > today`, and keeps the rest. Recent totals cover the `calendar_fairness_months` months before the planned one.
- The fingerprint is the SHA-256, in hex, of the sorted lines `-date|userId` for removed and `+date|userId` for added. `AutoAssign` recomputes it under the lock; a missing one is 400, a different one is 409: "The calendar changed. Check the new plan."
- One audit entry per run: `Auto-assigned January 2027 for <team>`, with the mode, the switches, days filled, and each person's total before and after.
- `POST .../auto-assign/preview` goes on the route guard's list with the reason "works out a plan and stores nothing"; its use case is a `Get...`, so the use-case guard already skips it.

- [ ] **Step 1:** Write failing tests, one per rule above, plus:
  - Access table for SuperAdmin, PM, a Lead of this team, a Lead of another team, a Member of this team, a Member of another team, someone in no team, and signed out, on every calendar route.
  - A Member's response has `daysOff: null` on every day.
  - Preview stores nothing (row and audit counts unchanged).
  - Preview, then a day edited by hand, then save: 409 and nothing stored.
  - Two saves of one plan at the same moment: one succeeds, one gets 409, and no day has duplicates.
  - `StartOver` keeps hand-made and past assignments; `FillEmpty` changes no existing row.
  - A passed month and one too far ahead are refused on `month`.
  - Changing `calendar_members_per_day` to 3 changes no saved row, and the next `FillEmpty` tops days up to 3.
- [ ] **Step 2:** Run by filter. Expected: FAIL. **Step 3:** Implement. **Step 4:** Run the three projects. Expected: PASS.
- [ ] **Step 5:** Commit `feat(api): calendar, days off and auto-assign`.

---

### Task 9: Teams and Holidays screens

**Files:**
- Create: `frontend/src/features/teams/{TeamsPage,TeamModal,ArchiveTeamModal}.tsx`, `api.ts`, `types.ts`, `index.ts` and tests; `frontend/src/features/holidays/{HolidaysPage,HolidayModal,DeleteHolidayModal,UsualHolidaysModal}.tsx`, `api.ts`, `types.ts`, `index.ts` and tests; `frontend/src/shared/components/{PeoplePicker,ConfirmAssignmentsModal}.tsx`
- Modify: `features/auth/access.ts`, `app/App.tsx`, `features/users/EditUserModal.tsx`

**Produces:** `PeoplePicker({ id, label, people, selected, onChange, error })`, a searchable tick list with a maximum height; `ConfirmAssignmentsModal({ name, action, dates, busy, onConfirm, onClose })`, whose button is named after the action, for example "Move Ana" or "Deactivate Ben".

- [ ] **Step 1:** Write failing tests: lists filter and sort; field errors sit beside their field; choosing someone from another team says "Moves from <team>"; a `needsConfirmation` answer opens the confirmation with its dates, and confirming repeats the call with `confirm: true`; Archive is not offered while a team has members, and the screen says why; `Add usual holidays` lists a year with those already present unticked and disabled.
- [ ] **Step 2:** Run `npm --prefix frontend test -- teams holidays`. Expected: FAIL. **Step 3:** Implement following the Users page's structure. **Step 4:** Run `test`, `lint`, `typecheck` and `build` together. Expected: PASS.
- [ ] **Step 5:** Check both screens in the browser at desktop and phone width. Commit `feat(web): teams and holidays`.

---

### Task 10: Calendar screen

**Files:**
- Create: `frontend/src/features/calendar/{CalendarPage,CalendarGrid,CalendarDayList,DayModal,DaysOffModal,TotalsTable}.tsx`, `month.ts`, `api.ts`, `types.ts`, `index.ts` and tests
- Modify: `features/auth/access.ts` (Calendar first), `app/App.tsx`, `shared/styles/global.css`

**Interfaces:** `month.ts` exports `monthGrid(month: string): (string | null)[]` (Monday first), `addMonths(month: string, count: number): string`, `monthLabel(month: string): string`. `CalendarGrid` and `CalendarDayList` take the same props: `{ calendar, meId, preview, onOpenDay }`, where `preview` is null here and used in Task 11.

- [ ] **Step 1:** Write failing tests:
  - `monthGrid('2027-01')` starts with four nulls; `addMonths('2027-01', -1)` is `2026-12`.
  - Team and month come from the address (`?team=&month=`) and stay there; with none given, the caller's first team and the current month are used.
  - Weekend, holiday name, `1 of 2` on today and later days only, over-number mark, and your own days marked in text as well as colour.
  - A Member gets no buttons, no days off and no day dialog. A manager gets all three.
  - The day dialog shows totals, disables people who are off with the reason, sends `expectedUserIds`, and on 409 shows the message with fresh names.
  - Days off: single date or range, then the confirmation from Task 9.
  - Below 720px the list is shown and today is scrolled into view.
  - In no team: "You are not in a team yet. Ask your PM to add you."
- [ ] **Step 2:** Run `npm --prefix frontend test -- calendar`. Expected: FAIL. **Step 3:** Implement. **Step 4:** Run the four checks together. Expected: PASS.
- [ ] **Step 5:** Check in the browser at both widths, by mouse and by keyboard. Commit `feat(web): team calendar`.

---

### Task 11: Auto-assign screen

**Files:**
- Create: `frontend/src/features/calendar/{AutoAssignModal,PreviewBar}.tsx` and tests
- Modify: `CalendarPage.tsx`, `CalendarGrid.tsx`, `CalendarDayList.tsx`, `TotalsTable.tsx`, `api.ts`, `types.ts`

- [ ] **Step 1:** Write failing tests: both switches start off and the mode starts at `Fill empty places`; the preview marks new and removed people in text as well as colour, updates the totals and lists short days; `Save plan` sends the fingerprint, then shows a toast and the saved calendar; on 409 the message appears and a fresh preview replaces the old one; `Discard` restores the calendar; changing the team or month while previewing asks first; days cannot be opened during a preview; `Auto-assign` is not offered for a passed month.
- [ ] **Step 2:** Run `npm --prefix frontend test -- calendar`. Expected: FAIL. **Step 3:** Implement. **Step 4:** Run the four checks together. Expected: PASS.
- [ ] **Step 5:** Commit `feat(web): auto-assign with preview`.

---

### Task 12: Documents, whole-app check and handover

**Files:**
- Create: `docs/architecture/backend.md`, `docs/architecture/frontend.md`, `docs/testing/manual-test-plan.md`
- Modify: `README.md` (what it does, first-time setup, running, testing)

- [ ] **Step 1:** Write the documents. The manual test plan has numbered cases for each role, from sign-in to auto-assign.
- [ ] **Step 2:** Run at the same time: the three back-end test projects, `npm test`, `lint`, `typecheck`, `build`, and the vulnerable package check. Expected: all PASS, none vulnerable.
- [ ] **Step 3:** With both servers running, go through the manual test plan as SuperAdmin, PM, Lead and Member, using accounts made on the Users screen. Fix what fails, with a test first.
- [ ] **Step 4:** Check that no secret is tracked: search the branch for passwords, `Password=` and `Jwt:Key` values.
- [ ] **Step 5:** Commit `docs: architecture and test plan`. Leave the app running, tell the user what to try, and wait. Do not push or merge.
