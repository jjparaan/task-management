# Front-end architecture

Vertical slices. `@/` means `src/`.

| Folder | Holds |
|---|---|
| `src/app` | The route table, providers and the layout with the sidebar. No business logic |
| `src/features/<name>` | One capability: its pages, components, `api.ts`, `types.ts` and tests. `index.ts` is its public face |
| `src/shared` | The API client, components, helpers and styles used by more than one slice |

Slices: `auth`, `calendar` (the Scheduler), `my-calendar`, `teams`, `holidays`, `users`, `roles`, `settings`, `audit`, `notifications`.

**Dependency rules, enforced by ESLint:** `app` may use features and shared; a feature may use shared, and another feature only through its `index.ts` and only if it is on the list in `eslint.config.js`; `shared` uses neither.

## How things are done

- **Routes and menu.** `features/auth/access.ts` lists every module with its permission (none for My Calendar, which everyone has), path and label. The sidebar, the page someone lands on and the way back after signing in all follow it.
- **Server data** goes through TanStack Query. Admin lists start with the key `['admin', ...]`, everything on the Scheduler, on My Calendar and in the bell with `['calendar', ...]`. A change elsewhere that shows there (a team, a holiday, a setting, a user) invalidates `['calendar']`.
- **Forms.** `saveFailure` splits a failed save into field errors and one message for the form.
- **Confirmations.** `ConfirmModal`, with a button named after the action. `ConfirmAssignmentsModal` answers the server's "are you sure?" and lists the days. Only one modal is open at a time: the question replaces the form, which keeps what was typed.
- **Dialogs and popups.** Render them inside `Presence`, which keeps them on screen until their closing animation has ended. `Modal` measures its button and itself once, before the first paint, and grows from there; on a phone it only fades. Focus and scrolling are given back at once. A dialog that replaces another does not animate, so the page behind does not flicker.
- **Long dialogs.** `.modal` is never taller than the window: it scrolls inside itself and its buttons stay in view. Give the form `modal-fill` when one list should take the room that is left and scroll instead, as `TeamPeople` does. A form with much to check before saving has `size="wide"` or `"widest"` and is in columns, with what was chosen always in view. Each section is a `.panel` with its own heading, and only a panel that is too long scrolls.
- **On/off choices.** `Toggle`, a checkbox announced as a switch. Ticking items in a list stays with plain checkboxes.
- **First load.** `FirstLoad` with shapes in the layout of the page (`TableShapes`, or a slice's own such as `RolesShapes`). They show after 200 ms. A new filter, sort, page or year keeps the old rows (`keepPreviousData`); a new month shows its own dates at once and only the names wait.
- **The bell.** `NotificationBell` sits in the top bar for everyone and asks again every minute. Its key is `['calendar', 'notifications']`, so everything that refreshes a calendar refreshes it. A reminder leads to `/my-calendar?month=...&day=...`, which opens that day.
- **Months.** `shared/lib/month.ts`, `MonthNav` and `MonthShapes` serve both calendars. `shared/lib/useDayDrag.ts` follows the mouse while something is dragged to another day. It does not use the browser's own drag and drop, which hands the drag to the system: in one Chrome it ended as soon as it began.
- **Dates.** `DatePicker`, with a `Today` button whenever today can be picked.
- **Motion.** Only `transform` and `opacity`, 120 to 200 ms, closing faster than opening, in plain CSS. The last rule of `global.css` turns all of it off for `prefers-reduced-motion`.
- **Tables.** `data-table` with `SortableHeader` and `FilterBar`. Below 720px each row becomes a card and `SortSelect` replaces the headers.
- **Styles.** One file, `shared/styles/global.css`. Colour is never the only sign: "New", "Removed", "You" and "Today" are also written.

## Calendar slice

People see it as the Scheduler, at `/scheduler`; `/calendar` leads there. The slice, `/api/calendar` and the permission keys keep the old name.

| File | Does |
|---|---|
| `CalendarPage` | The team and month (kept in the address), which dialog is open, and the plan being previewed |
| `dayView.ts` | What one day shows, for the grid and the phone list alike |
| `CalendarGrid`, `CalendarDayList` | The month on a wide screen, where names can be dragged, and on a phone |
| `moves.ts` | The rules of dragging, without any screen: where a name may go, the month with the moves in it, the warnings, and the list of moves the reasons belong to |
| `notes.ts`, `DayNotes` | What a saved move says on each of its days, and the list in the day's window |
| `DayModal`, `DaysOffModal` | Changing a day by hand; recording planned days off |
| `UnexpectedLeaveModal` | Recording leave from today on, with who covers each day |
| `OffDates`, `RecordedOff` | What those two share: From and To, and the month's list with Remove, for all or some days of a leave |
| `AutoAssignModal`, `PreviewBar` | The choices, then the plan or the moved names, with warnings, Undo, Save and Discard |
| `ClearMonthModal` | The question before a month is cleared, with the numbers from `clearable.ts` |
| `TotalsTable` | Days per person, before or with the plan |

## Adding a slice

1. Create `src/features/<name>` with an `index.ts`.
2. Add it to `SLICES` in `eslint.config.js`.
3. Add its route in `app/App.tsx`, and its line in `features/auth/access.ts`.

## Tests

`renderApp(url)` renders the whole app at an address. `mockApi(routes)` replaces `fetch` and fails on any call without a route, and `signedIn(role)` provides the signed-in user and an empty bell. Tests find things the way a person does: by label, role and text.

## My Calendar slice

| File | Does |
|---|---|
| `MyCalendarPage` | The month and the open day (kept in the address), which dialog is open, and moving an entry, which shows at once and can be undone |
| `MyMonthView`, `MyDayContent` | The month on a wide screen and on a phone, and what one day shows in both |
| `MyDayModal`, `EntryModal`, `DeleteEntryModal` | A whole day; adding and editing; the question before deleting, with one date or all of them |
| `entries.ts` | The labels, and what may be dragged where |
