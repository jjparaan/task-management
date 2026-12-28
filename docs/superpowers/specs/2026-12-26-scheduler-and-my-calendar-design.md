# Scheduler and My Calendar: design

Date: 2026-12-26. Status: approved by the user on 2026-12-26.

## 1. Goal

The module that assigns people to days is now called **Scheduler**. The name Calendar is free for a personal one: **My Calendar**, where
each person keeps their own reminders and notes and sees their own days from the Scheduler.

## 2. Decisions

| Question | Decision |
|---|---|
| Who sees a person's entries | Only that person. Not PM, Lead or Superadmin, and the audit log does not record them |
| Days from the Scheduler | Shown, view only, in a color of their own |
| How a reminder reaches the person | The bell in the app |
| When it is due | Chosen per reminder; System Config holds the starting choice |
| Repeating | Every day, week, month or year, with an optional end date |

## 3. Rename

- The menu, page title, permissions, messages and audit area say Scheduler. The page is at `/scheduler`; `/calendar` leads there.
- The settings `calendar_...` become `scheduler_...` and keep their values.
- Names nobody sees stay: the permission keys (`calendar_view`, `calendar_manage`), `/api/calendar`, the audit area and action codes as
  stored, and the code folders. Audit entries are never rewritten, so a stored `Calendar` is shown as Scheduler.

## 4. My Calendar

Everyone with an account has it, without a permission. It comes after Scheduler in the menu, and Scheduler stays the first page for
those who may open it. Someone whose role opens no module lands on My Calendar, so the "No access yet" page is gone.

**Entries.** A reminder has a title (up to 120 characters), a date, and optionally a time and details (up to 1,000 characters). It also has
`Remind me` and `Repeat`. A note has a title, a date and optional details, and never rings. Notes can be on any day. A reminder's date must
be today or later when it is set or changed.

**Repeats.** A repeat follows the first date. In a month without that day (the 31st, February 29) it falls on the month's last day. Editing
changes the whole series. Deleting asks: this date only, or all of them.

**The month.** Monday first, with holidays, `This month` and arrows, and a list of days on a phone. Each day shows the person's assigned
day (teal), days off (gray), reminders (blue) and notes (violet). Each type also has an icon, and a legend names them. A day shows five
entries, then how many more there are.

- Choosing an entry opens it. Choosing a day opens everything on it, with `Add reminder` and `Add note`.
- On a wide screen an entry can be dragged to another day. It is saved at once and can be undone. Repeating reminders, and reminders whose day has
  passed, cannot be dragged. A reminder cannot be dropped on a past day.

## 5. Reminders in the bell

- Everyone has the bell. The "nobody is assigned" notifications still go only to those who manage a team.
- A reminder appears from the start of the day that is `Remind me` days before its date, and stays until it is read. The time is shown with
  it; the bell does not ring at that time.
- A repeating reminder is in the bell once: its latest date that is due. A newer one takes its place.
- A read one stays for `notification_read_retention_hours`. Changing the date, time, repeat or `Remind me` makes it unread again.
- `reminder_default_days_before` (default 1, range 0 to 30) is the starting choice for new reminders. Changing it never changes saved ones.

## 6. Data

| Table | Fields | Rules |
|---|---|---|
| `CalendarEntries` | Id, UserId, Kind (`Reminder`, `Note`), Title, Details, Date, Time, DaysBefore, Repeat (`None`, `Daily`, `Weekly`, `Monthly`, `Yearly`), Until, CreatedAt | Index on UserId and Date. Removed with the account |
| `CalendarEntrySkips` | EntryId, Date | A date of a series that was deleted alone |
| `ReminderReads` | EntryId, Date, ReadAt | One date of a reminder that was read |

Entries are stored as plain text: nobody can open them in the app, but whoever administers the database could read them.

## 7. API

All for the signed-in person only. Someone else's entry answers 404.

| Route | Does |
|---|---|
| `GET /api/my-calendar?month=2027-01` | The month: holidays, own assigned days and days off, and entries on each date |
| `POST /api/my-calendar/entries`, `PUT /api/my-calendar/entries/{id}` | Adds or changes an entry |
| `DELETE /api/my-calendar/entries/{id}?date=2027-01-15` | Deletes one date of a series; without `date`, the whole entry |
| `GET /api/notifications` | Now for everyone; `reminders` beside `items` |
| `POST /api/notifications/reminders/read` | Marks one date of a reminder read. `read-all` covers reminders too |

## 8. Left out

Sharing entries, email and pop-ups, ringing at an exact time, changing one date of a series, clearing a month, and reasons for moves.
