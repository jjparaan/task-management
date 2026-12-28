# Manual test plan

About 30 minutes. Use a local database, not real data.

**Setup:** start the API and the front end (see the README) and open <http://localhost:5174>.

## 1. Superadmin: set things up

| # | Do | Expect |
|---|---|---|
| 1.1 | Sign in as the Superadmin with a wrong password once, then the right one | "Invalid username or password.", then the Scheduler |
| 1.2 | Look at the sidebar and open Administration | Scheduler and My Calendar, then Teams, Holidays, Users, System Config, Roles, Audit log |
| 1.3 | Users: add one PM, one Lead and four Members | Each appears in the list |
| 1.4 | Teams: add "Alpha" with the Lead as lead and the four Members as members | One team, with four members |
| 1.5 | Holidays: choose next year, then `Add usual holidays` | A tick list. After adding, the same list shows them as already listed |
| 1.6 | System Config: set `scheduler_members_per_day` to 0 and save, then to 2 | The first is refused with the allowed range, the second is saved |

## 2. PM

| # | Do | Expect |
|---|---|---|
| 2.1 | Sign in as the PM | No System Config and no Roles in the sidebar |
| 2.2 | Users | The Superadmin is not listed. A PM account cannot be added |
| 2.3 | Teams: add "Beta" and move a member of Alpha to it | The list says "Moves from Alpha". If they had later assignments, a question lists the days first |
| 2.4 | Scheduler: change the team | Both teams can be chosen and changed |
| 2.5 | Teams: `Edit` Alpha, also in a low browser window | The name and the chosen leads and members on the left, everyone to pick from in columns on the right, each with a `Lead` and a `Member` tick. Each part has its own box. On a normal screen nothing scrolls; with many people or in a low window only the box that is too long does, and `Save` stays in view |

## 3. Lead: the Scheduler

| # | Do | Expect |
|---|---|---|
| 3.1 | Sign in as the Lead | Only Scheduler and My Calendar in the sidebar. The Scheduler shows Alpha |
| 3.2 | Next month: choose a day, tick one person, save | The day shows them and "1 of 2" |
| 3.3 | `Add days off` for someone, over a week | The days show "Off: ..." |
| 3.4 | Open one of those days | That person cannot be ticked: "Day off" |
| 3.5 | `Add days off` on the day from 3.2 for the person assigned there | A question names the day before anything is removed |
| 3.6 | `Auto-assign`, both switches off, `Preview plan` | New people are marked "New", weekends and holidays stay empty, totals are within one day of each other. Days off can make a small difference |
| 3.7 | Choose `Next month` during the preview | "Discard this plan?" |
| 3.8 | `Save plan`, then reload the page | The plan is still there |
| 3.9 | `Auto-assign` again with `Fill empty places` | "Every day is already filled" (or only the short days) |
| 3.10 | `Auto-assign` with `Redo auto-assigned days` and `Include weekends` | Hand-made assignments stay, weekends are filled and shared evenly |
| 3.11 | In two windows, open the same day; save a change in one, then in the other | The second is refused and shows the fresh names |
| 3.12 | `Clear` on this month, then `Clear month` | The question says how many assignments go. After it, today and earlier days, days off and holidays are still there |
| 3.13 | `Clear` on a month with nobody after today | "Nobody is assigned after today in this month", and only `Cancel` works |
| 3.14 | `Add unexpected leave` for someone assigned today | They are marked "(assigned today)". `Who covers` suggests the free member with the fewest days |
| 3.15 | Save it | The other person is on today, and the day says "Unexpected leave: ..." in red |
| 3.16 | The same for several days, with `No replacement` on one | The message says one day has no replacement, and that day shows as short |
| 3.17 | `Remove` it under "Recorded in" | The mark goes; whoever covered stays |
| 3.18 | In any date field, page to another month and choose `Today` | Today is filled in |
| 3.19 | On a computer, drag a name to another day | `Changes to` and the month appear above the calendar. The name follows the mouse while you hold it, and Esc puts it back. After you drop it, it is "New" there and "Removed" where it was |
| 3.20 | Drag a name onto a name on another day | The two swap |
| 3.21 | Hold a name over a day off of that person, then over a day they already have | The day says why, and letting go changes nothing |
| 3.22 | Move a name so that a day is short, or one person gets two more weekend days than another | A light yellow list names what is off. `Save plan` still works |
| 3.23 | `Undo last move`, then `Discard` | One step back, then the calendar as it was |
| 3.24 | `Auto-assign`, `Preview plan`, drag a name, `Save plan`, reload | The plan is saved with the moved name |
| 3.25 | `Add days off`: `Remove` on a leave of several days, tick two, `Remove 2 days` | Only those two go |
| 3.26 | Move two names, type a reason under `Why?` for one, `Save plan` | Both names have a note icon. Pointing at it shows where they came from, and the reason |
| 3.27 | Open the day a name was moved to, then the day it left | `Notes` on both: the move, the reason or "No reason given", who did it and when |
| 3.28 | Sign in as a member of that team | No icons and no notes |

### The bell

| # | Do | Expect |
|---|---|---|
| 3.29 | As the Superadmin, set `notification_empty_month_days` to 31. As the Lead, `Clear` next month | The bell shows 1. Its list says "Alpha: nobody is assigned in" and the month |
| 3.30 | Go to another month, then choose the notification | It opens next month. The badge goes, and the row is no longer shaded |
| 3.31 | Assign one person on any day of next month | The notification disappears |
| 3.32 | Empty that day again | It is back, unread |
| 3.33 | Set `notification_empty_month_days` to 0 | Next month is not in the bell |

## 4. Member

| # | Do | Expect |
|---|---|---|
| 4.1 | Sign in as a Member | Only Scheduler and My Calendar. Their own days are highlighted and marked "You" |
| 4.2 | Look for buttons on days, days off, Auto-assign | None. Who is off is not shown |
| 4.3 | Open `/users` in the address bar | "Access denied" |
| 4.4 | Sign in as someone in no team | "You are not in a team yet. Ask your PM to add you." |

### My Calendar

| # | Do | Expect |
|---|---|---|
| 4.5 | Open My Calendar as someone who is assigned and has a day off this month | Their assigned days in teal and days off in gray, both view only. The colors are named above the month |
| 4.6 | `Add reminder` for today with a time | It is on the day in blue, and the bell shows 1 at once |
| 4.7 | Choose it in the bell | Its day opens. The badge goes |
| 4.8 | `Add reminder` for four days from now, `Remind me` 3 days before | Not in the bell until tomorrow |
| 4.9 | `Add note` on a past day | It is there in violet. The bell does not change |
| 4.10 | Drag a reminder to another day, then `Undo` | It moves at once, a message names the new day, and `Undo` puts it back |
| 4.11 | Drag a reminder over a past day | "This day has passed", and letting go changes nothing |
| 4.12 | Add one that repeats every month from the 31st | It is on the last day of a shorter month. It cannot be dragged |
| 4.13 | Open one of its dates, `Delete`, then `Only` that date | Only that date goes. `All dates` takes the rest |
| 4.14 | Open My Calendar and the Audit log as the Superadmin | None of the Member's entries in either |
| 4.15 | As the Superadmin set `reminder_default_days_before` to 5. As the Member `Add reminder` | `Remind me` starts with 5 days before |
| 4.16 | Open `/calendar` in the address bar | The Scheduler opens |

## 5. Accounts and audit

| # | Do | Expect |
|---|---|---|
| 5.1 | Enter a wrong password three times for a Member | The account is locked. Users > Edit > Unlock (as Superadmin) opens it again |
| 5.2 | Switch off a Member who has later assignments | A question lists the days. Afterwards they are gone from those days and can no longer sign in |
| 5.3 | Audit log as the PM: filter by area Scheduler | Every change above, also those made while it was called Calendar, with names before and after, and the reasons for moved names. Nothing can be edited |

## 6. Phone (375px wide)

| # | Do | Expect |
|---|---|---|
| 6.1 | Open the Scheduler, then My Calendar | A list of days with today in view. No sideways scrolling |
| 6.2 | Open the menu, a day, days off and Auto-assign | Everything fits and can be tapped |
| 6.3 | Teams, Holidays, Users | Rows are cards, with a sort choice in the filter bar |

## 7. Motion

| # | Do | Expect |
|---|---|---|
| 7.1 | Open and close `Auto-assign`, `Edit` on a user, and a day of the calendar | The dialog grows a little from its button and goes back faster. No flicker, and the page behind does not move sideways |
| 7.2 | Close a dialog and press another button straight away | The button works at once |
| 7.3 | Record days off for someone already assigned | The question takes the place of the form, without the page flashing |
| 7.4 | `Edit` a user, press and hold `Active`, then let go | The knob stretches, then slides. Nothing is saved until `Save` |
| 7.5 | In the browser's developer tools choose a slow network (Network > Slow 4G), then reload each page | Grey shapes in the layout of the page, then the content, which does not jump |
| 7.6 | At normal speed, go from page to page and from month to month | No grey flash when a page is quick |
| 7.7 | Phone width: open a dialog | It only fades |
| 7.8 | Windows Settings > Accessibility > Visual effects > Animation effects off, then reload | Nothing moves; everything still works |

## Known limits

- A Superadmin account cannot be put in a team: PMs never see Superadmin accounts. A Superadmin can open every team's calendar.
- Eid'l Fitr, Eid'l Adha, Chinese New Year and one-off holidays are added by hand once announced.
- The bell tells about months with nobody at all and a person's own reminders, not about days that are short.
