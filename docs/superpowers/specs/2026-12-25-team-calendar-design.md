# Team calendar and system modules: design

Date: 2026-12-25. Status: approved by the user on 2026-12-25, with two instructions applied here: keep the system modules
consistent with `system-module-standard`, and use judgement on how leave affects fairness (section 5).

**Changed later** by [Scheduler and My Calendar](2026-12-26-scheduler-and-my-calendar-design.md). Where this page differs, that one is right:

- What this page calls the Calendar module is now the Scheduler, at `/scheduler`. The audit area is still stored as `Calendar` and shown as Scheduler.
- The settings `calendar_...` are now `scheduler_...`, and there is a new one, `reminder_default_days_before`.
- Everyone has the bell, and it also shows a person's own reminders. `/api/notifications` needs a signed-in person, not `calendar_manage`.
- There is a second calendar, My Calendar, for everyone. Someone who cannot open the Scheduler lands there after signing in.

## 1. Goal

A PM, Lead or Superadmin plans which team members are available on which dates, by hand or with a fair auto-assign that fills a
whole month. Four system modules support it: Users, Roles, System Config and Audit Log.

This is the first release of `task-management`. Tasks themselves are not part of it.

## 2. Decisions already made

| Question | Decision |
|---|---|
| Coverage | A set number of members per day, held in System Config |
| Teams | One calendar per team; a member belongs to one team at a time |
| Days off | Recorded by a PM, Lead or Superadmin; auto-assign skips them |
| Weekends and holidays | Two separate switches on auto-assign, both off at first |
| PM and Lead | PM manages all teams, accounts, holidays and reads the audit log. Lead manages only the teams they lead |
| Superadmin | Can do everything, including creating PM accounts |
| System modules | Consistent with `system-module-standard`; only the choices it leaves to each project are made here |
| Leave and fairness | Totals stay equal, so days off are made up later in the month. A setting can change this |
| Project folder | `C:\Users\01PH1714.Jhuan.P\Documents\JJ\projects\task_management` |

## 3. Roles and permissions

Built-in roles: **SuperAdmin, PM, Lead, Member**. A SuperAdmin can add custom roles.

| Permission | Gives | PM | Lead | Member |
|---|---|---|---|---|
| `calendar_view` | See the calendar of your own team, or of teams you lead | yes | yes | yes |
| `calendar_manage` | Assign, auto-assign and record days off in those teams | yes | yes | |
| `all_teams` | Extends the two above to every team | yes | | |
| `teams` | Create, edit and archive teams, and set their leads and members | yes | | |
| `holidays` | Edit the holiday list | yes | | |
| `users` | Accounts (PM and SuperAdmin only, cannot be granted to another role) | yes | | |
| `audit` | Read the audit log | yes | | |
| `system_config` | Settings (SuperAdmin only, cannot be granted) | | | |
| `roles` | Roles and their permissions (SuperAdmin only, cannot be granted) | | | |

- The table shows the starting grants. A SuperAdmin can change them on the Roles screen, apart from the reserved ones: `users`, `system_config` and `roles`.
- `calendar_manage` cannot be held without `calendar_view`: saving a role with the first also grants the second.
- A Lead's reach comes from being named as a lead of a team, not from the role alone. A Lead who leads no team manages nothing.
- A team the caller may not see answers 404, so its existence is not revealed.

### Who can manage which account

The standard's rules, with PM in the place of Medical Depot's Owner:

- Nobody changes their own account on the Users screen.
- SuperAdmin accounts cannot be assigned or changed on screen, and are invisible to everyone but a SuperAdmin.
- PM accounts are managed by a SuperAdmin only. A SuperAdmin can also create them, which Medical Depot does not offer for Owner; this was
  asked for.
- A PM manages Lead and Member accounts, and accounts on custom roles whose permissions the PM also holds.

## 4. System modules

Users, Roles, System Config and Audit Log follow the saved `system-module-standard` as written: sign-in by username, lock after three
wrong passwords, sessions that end when an account changes, live permission checks, append-only audit entries and the two audit
guard tests. Only the choices it leaves to each project are listed here.

**Settings**

| Name | Default | Range | Meaning |
|---|---|---|---|
| `calendar_members_per_day` | 2 | 1 to 50 | Members needed on each day, for every team |
| `calendar_fairness_months` | 3 | 0 to 12 | Earlier months auto-assign looks at to break ties; 0 turns this off |
| `calendar_leave_lowers_share` | 0 | 0 to 1 | 0 = days off are made up later in the month, so totals stay equal. 1 = days off lower a person's share |
| `calendar_max_months_ahead` | 12 | 1 to 24 | How far ahead days can be assigned, by hand or automatically |
| `notification_empty_month_days` | 7 | 0 to 365 | Days before a month starts when the bell warns that nobody is assigned in it; 0 = only once it has started |
| `notification_read_retention_hours` | 48 | 1 to 720 | Hours a notification stays in the bell after it is read |
| `audit_page_size` | 25 | 1 to 100 | Entries per page in the audit log |

Changing `calendar_members_per_day` never changes saved assignments. It applies to the next auto-assign and to the "1 of 2" count shown
on today and later days.

**Audit areas:** Calendar, Teams, Holidays, Users, Roles, Settings, SignIn.

| Action | Recorded as |
|---|---|
| `calendar.day_changed` | The team and date, with the names before and after |
| `calendar.auto_assigned` | One entry per run: team, month, the options used, days filled, and each person's total before and after |
| `calendar.people_moved` | One entry per save: team, month, the names before and after on each changed day, and any reasons given |
| `calendar.month_cleared` | One entry: team, month, and whose assignments went on which days |
| `calendar.days_off_added`, `calendar.days_off_removed` | The person, the dates, and any assignments removed as a result |
| `calendar.unexpected_leave_added` | The person, the dates, and who covers each day |
| `team.created`, `team.updated`, `team.archived`, `team.restored` | Name, leads and members before and after |
| `holiday.created`, `holiday.updated`, `holiday.deleted` | Date and name. Adding the usual holidays for a year is one entry |

Users, Roles, Settings and SignIn keep the action codes from the standard.

## 5. Calendar rules

All dates are Philippine calendar days. "Today" is today in the Philippines. A **special day** is a Saturday, a Sunday or a day on the holiday
list.

### Assigning by hand

- Choosing a day opens a small dialog listing the team's active members, each with their total for the month. Tick or untick, then save.
- The number per day is a guide, not a limit. Today and later days show, for example, `1 of 2`; a day over the number is marked too.
- A member who is off that day cannot be ticked. The dialog says why.
- Past days can be corrected by hand. Every change is in the audit log.
- A person can hold only one assignment per date.
- If someone else changed the day while the dialog was open, saving is refused with a message and the dialog shows the current names.

### Moving and swapping names

- On a wide screen, a name can be dragged to another day of the month to move it, or onto another name to swap the two. On a phone, days
  are changed by choosing them.
- Moves collect on the calendar, marked "New" and "Removed", until `Save plan`. `Undo last move` takes back one step and `Discard` drops
  them all. The same works on an auto-assign plan that is not saved yet; there, `Discard` drops the plan too.
- A name cannot be dropped on a day that person already has or is off. The day says why while the name is held. Past days are not
  changed this way.
- A light warning lists what the moves have made worse: weekends and holidays no longer even, or a day now short or over. It never blocks saving. Moves
  that harm nothing give no warning.
- Moved names count as set by hand, so `Redo auto-assigned days` keeps them.
- **Why.** Each move, or swap, has a line where a reason can be typed (optional, up to 200 characters). A name dragged on from where it was just
  dropped is still one move, and one that is taken back leaves nothing.
- Every saved move leaves a note: who, from where to where, the reason if given, who moved them and when. The name gets a small icon, and the
  window of either day lists its notes, past days too. Notes are never changed, and stay when the month is cleared.
- Only people who can manage the calendar see notes, because a reason can be private.
- All moves are saved together or not at all. If the calendar changed meanwhile, or someone has that day in another team, saving is
  refused with a message.

### Days off

- Recorded for one member as a single date or a range, up to 90 days at a time. No reason is asked for or stored, to avoid
  keeping private information.
- If the member is already assigned on one of those dates, the dialog names the dates and asks for confirmation. Saving removes
  those assignments, and the days then show as short.
- `Remove` on a leave of several days lists its days, to remove all or only some. A single day goes at once.
- Only people who can manage the calendar see days off. Members do not see each other's.

### Unexpected leave

- For someone who suddenly cannot come: today or later, one day or a range. It is a day off marked as unexpected, so auto-assign skips
  it too, and the calendar shows it apart ("Unexpected leave: ..."). Still no reason is stored.
- The window lists each day the person is assigned, with the free members of the team, fewest days that month first. The first is
  suggested, and over several days the suggestions take turns. A day that still has enough people without them gets no suggestion.
- One save records the leave, takes the person off and puts the chosen people on, as assigned by hand. A day can be left without a
  replacement. If the calendar changed meanwhile, nothing is saved and the window shows who is free now.
- Removing the leave does not bring the person back, and whoever covers stays.

### Clearing a month

- `Clear` takes everyone off the days after today in the month on screen, those set by hand too. Today and earlier, days off and
  holidays stay.
- It asks first, with the number of assignments and how many were set by hand. If the calendar changed meanwhile, nothing is removed
  and the question shows the new number.

### Auto-assign

Inputs: the team, the month, `Include weekends`, `Include holidays`, and one of two modes:

- **Fill empty places** (chosen at first): keeps everyone already assigned and only fills days that are short.
- **Redo auto-assigned days** (first named "Start over"; still `StartOver` in the code): also removes what an earlier auto-assign placed, then plans again. Assignments made by hand are kept.

In both modes:

- Today and earlier days are never changed. A month that has fully passed cannot be auto-assigned.
- A holiday that falls on a weekend is included only when both switches are on.
- `Redo auto-assigned days` also removes auto-assigned people from days the switches now leave out.

**How people are chosen.** Members are active accounts in the team. For each included day, the free ones are ranked, and the top ones fill
the open places:

1. Special days are filled first, in date order. Rank: fewest special days this month, then fewest days this month, then fewest special days
   in the recent months, then the longest gap from their nearest assigned day.
2. Ordinary days follow, in date order. Rank: fewest days this month, then fewest days in the recent months, then the longest gap.
3. If people are still equal, a fixed order decides, so the same inputs always give the same plan.

Kept assignments count towards the month's totals from the start. Someone who joined the team during the month starts from the team's average
(rounded down), so they are not loaded with every remaining day.

**What this guarantees.** When nobody has days off, joined during the month or was assigned by hand, no two people differ by more than one
day in total, nor by more than one special day.

**Days off and a person's share.** With `calendar_leave_lowers_share` at 0, someone off for a week is given days elsewhere in the month where
possible, so totals stay close. At 1, "fewest days this month" is measured against the days each person is free: their days so far divided by
the included days on which they are not off (and the same for special days). Someone free for half the month then gets about half the days.

**When there are too few people,** a day is left short and listed in the preview. Nobody is assigned on a day off to fill a gap.

**Preview, then save.** The preview shows the month with new and removed people marked, each person's total and special-day total, and any
short days. Nothing is stored until `Save plan`. On saving, the server works the plan out again: if the calendar, team, holidays or settings
changed in a way that alters it, saving is refused and the new preview is shown.

### Notification bell

- One notification per team and month in which nobody is assigned on any day. A month is listed from `notification_empty_month_days`
  days before it starts, and while it is the current month. Months too far ahead to plan are not listed.
- Only people who can manage the team's calendar get it. A team without members is left out. Others see no bell.
- Choosing one marks it read and opens that team and month. `Mark all as read` marks every one.
- Read marks are per person. A read one stays for `notification_read_retention_hours`, then stays hidden while the month is empty.
  Once somebody is assigned it disappears for everyone; if the month is emptied again, it is new again.
- Reading is personal screen state, so it is not in the audit log.

### When people or teams change

- **Moving or removing a member, or deactivating an account:** assignments after today are removed after a confirmation that says how
  many. Today and earlier stay, under the team they were made in.
- **Reactivating an account** puts the person back into planning. Removed assignments do not return.
- **Archiving a team** is refused while it still has members. An archived team keeps its history and can be restored.

## 6. Holidays

- One list for all teams: date and name, one holiday per date. It can be edited, and deleting asks for confirmation.
- `Add usual holidays` prepares a chosen year: New Year's Day, Maundy Thursday, Good Friday, Araw ng Kagitingan, Labor Day, Independence Day,
  Ninoy Aquino Day, National Heroes Day, All Saints' Day, Bonifacio Day, Immaculate Conception, Christmas Day, Rizal Day and the last day of
  the year. The list can be reviewed before saving, and dates already present are skipped.
- Holidays announced each year (Eid'l Fitr, Eid'l Adha, Chinese New Year, one-off declarations) are added by hand.
- Changing the list never changes saved assignments.

## 7. Screens

All screens follow the UI rules in `project-stack`. Everyone lands on Calendar.

| Screen | Contents |
|---|---|
| Calendar | Team, month with previous and next, and the month grid, Monday first. `Auto-assign`, `Add unexpected leave`, `Add days off` and `Clear` beside the title, for those who can manage. Totals per person below the grid. Your own days are highlighted. The team and month stay in the address, so going back keeps them |
| Teams | Table: Name, Leads, Members, Status. Add and Edit are modals; an active team can be archived |
| Holidays | Table: Date, Day, Name, filtered by year. `Add holiday` and `Add usual holidays` |
| Users, Roles, System Config, Audit log | As the standard |

- Teams, Holidays, Users, Roles, System Config and Audit log sit under a collapsible Administration group in the sidebar.
- Auto-assign opens a modal for the options, then shows the preview on the calendar itself with `Save plan` and `Discard`.
- Dragging a name shows `Changes to January 2027` above the grid, with the warning, `Undo last move`, `Discard` and `Save plan`.
- On a phone the grid becomes a list of days, with today in view.
- Someone in no team sees "You are not in a team yet. Ask your PM to add you."

## 8. Data

| Table | Fields | Rules |
|---|---|---|
| `Teams` | Id, Name, IsArchived, CreatedAt | Name is unique ignoring case, 2 to 60 characters |
| `TeamLeads` | TeamId, UserId | A team can have several leads, and a person can lead several teams |
| `TeamMembers` | UserId, TeamId, JoinedOn | UserId is unique: one team at a time |
| `Assignments` | Id, TeamId, UserId, Date, Source (`Manual`, `Auto`), CreatedAt, CreatedBy | UserId and Date are unique together; index on TeamId and Date |
| `DaysOff` | UserId, Date, Kind (`Planned`, `Unexpected`), CreatedAt, CreatedBy | UserId and Date are unique together; a range is stored as one row per day |
| `MoveNotes` | Id, TeamId, UserId, From, To, SwapUserId, Reason, CreatedAt, CreatedBy | One per move or swap; both days are in one month; Reason is optional, up to 200 characters |
| `Holidays` | Id, Date, Name | Date is unique |
| `NotificationReads` | UserId, TeamId, Month, ReadAt | One per person, team and month; notifications themselves are not stored |

Plus the Identity tables, `RolePermissions`, `SystemSettings` and `AuditEntries` from the standard. A lead takes part in the rotation only if
they are also added as a member of the team.

## 9. API

Errors are problem details, with validation errors keyed by field.

| Route | Permission |
|---|---|
| `POST /api/auth/login`, `GET /api/auth/me` | public (rate limited); signed in |
| `GET /api/calendar/teams` | `calendar_view`: the teams the caller may open, and whether they can manage each |
| `GET /api/calendar/{teamId}?month=2027-01` | `calendar_view`: days, assignments, holidays and totals; days off and notes only for those who can manage |
| `PUT /api/calendar/{teamId}/days/{date}` | `calendar_manage`: the chosen people, plus the list the caller started from |
| `PUT /api/calendar/{teamId}/days` | `calendar_manage`: several days after moving names, each with the list the caller started from, and a note per move; all or none, 409 when one has changed |
| `POST /api/calendar/{teamId}/auto-assign/preview` | `calendar_manage`: returns the plan and its fingerprint; stores nothing |
| `POST /api/calendar/{teamId}/auto-assign` | `calendar_manage`: the same inputs plus the fingerprint, and any names moved on the plan with their notes; 409 when the plan has changed |
| `POST /api/calendar/{teamId}/days-off` | `calendar_manage`: one member, from and to |
| `POST /api/calendar/{teamId}/days-off/remove` | `calendar_manage`: one member and the chosen dates |
| `GET /api/calendar/{teamId}/unexpected-leave?userId=&from=&to=` | `calendar_manage`: the days that person is assigned, and who is free for each |
| `POST /api/calendar/{teamId}/unexpected-leave` | `calendar_manage`: one member, from and to, and who covers each of those days; 409 when they have changed |
| `POST /api/calendar/{teamId}/clear` | `calendar_manage`: the month and the number of assignments shown; 409 when that number has changed |
| `GET /api/notifications`, `POST /api/notifications/read`, `POST /api/notifications/read-all` | `calendar_manage`: the caller's own bell |
| `GET`, `POST /api/admin/teams`, `PUT /api/admin/teams/{id}`, `POST .../{id}/archive`, `POST .../{id}/restore` | `teams` |
| `GET`, `POST /api/admin/holidays`, `PUT`, `DELETE .../{id}`, `GET .../usual?year=2027`, `POST .../bulk` | `holidays` |
| `/api/admin/users`, `/roles`, `/settings`, `/audit` | as the standard |

- An action that would remove assignments (adding days off, moving or removing a member, deactivating an account) first answers 409 with
  `needsConfirmation: true` and the affected dates. The screen asks, then repeats the call with `confirm: true`. Any other 409 is a refusal.
- The preview is a POST that writes nothing, so it is on the audit guards' exemption list with that reason.

## 10. Structure

The stack and layout follow `project-stack`: `TaskManagement.Domain`, `.Application`, `.Infrastructure` and `.Api` in `backend/src`, and
vertical slices in `frontend/src/features` (`auth`, `calendar`, `teams`, `holidays`, `users`, `roles`, `settings`, `audit`).

- **`AutoAssignPlanner`** is a plain class in Domain with no database or clock. It takes the days, members, days off, kept assignments, earlier totals
  and required number, and returns the plan. All fairness rules live there and are tested directly.
- **`TeamAccess`** in Application is the one place that decides which teams a caller can view or manage.
- **`UserPolicy`** in Application is the one place that decides who can manage whom.
- System modules are adapted from Medical Depot's code. None of its secrets, passwords or data are copied.
- Local ports: 5174 for the front end and 5081 for the API, if free. The database is `task_management` on the local PostgreSQL. Its password and the
  first SuperAdmin's go into .NET user secrets, never into the repository.

## 11. Testing

- **Planner:** the evenness guarantee over many team sizes, months and switch settings; days off, too few people, kept assignments, both modes,
  mid-month joiners, both values of `calendar_leave_lowers_share`, recent-month ties, a holiday on a weekend, and the same inputs giving the same plan.
- **API, against a throwaway PostgreSQL database:** every route by role; a Lead refused on another team; a Member unable to change anything; a PM
  unable to create or manage a PM; stale day edits and stale plans refused; the unique rules; confirmations.
- **Audit:** each action above writes the right entry, a refused change writes none, and both guard tests are in place.
- **Front end:** calendar, day dialog, preview, moving and swapping names with its warnings, phone list, and controls hidden without permission.
- **By hand:** a test plan in `docs/testing/`, covering each role from sign-in onward.

## 12. Not in this release

Tasks and assigning work, shifts within a day, a different number per team or per weekday, members requesting days off or swapping days,
notifications by email or for anything but empty months, exporting or printing, being in two teams at once, and people changing their own password.
