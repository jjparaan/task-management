import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { CALENDAR_KEY, myCalendarApi, myMonthKey } from './api'
import { DeleteEntryModal } from './DeleteEntryModal'
import { canDrag, inputOf } from './entries'
import { EntryModal } from './EntryModal'
import { MarkIcon } from './MarkIcon'
import type { Mark } from './MarkIcon'
import { MyDayModal } from './MyDayModal'
import { MyDayList, MyMonthGrid } from './MyMonthView'
import type { EntryKind, MyEntry, MyMonth } from './types'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { MonthNav } from '@/shared/components/MonthNav'
import { MonthShapes } from '@/shared/components/MonthShapes'
import { Presence } from '@/shared/components/Presence'
import { formatDay, todayInManila } from '@/shared/lib/format'
import { isMonth, monthLabel } from '@/shared/lib/month'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'
import { useMediaQuery, WIDE_TABLE } from '@/shared/lib/useMediaQuery'

type Dialog = { kind: 'form'; entryKind: EntryKind; entry: MyEntry | null; date: string } | { kind: 'delete'; entry: MyEntry }

const legend: { mark: Mark; label: string }[] = [
  { mark: 'assigned', label: 'Assigned in Scheduler' },
  { mark: 'off', label: 'Day off' },
  { mark: 'reminder', label: 'Reminder' },
  { mark: 'note', label: 'Note' },
]

/** A person's own calendar, which nobody else can open: their reminders and notes, beside their days from the Scheduler. */
export function MyCalendarPage() {
  const queryClient = useQueryClient()
  const wide = useMediaQuery(WIDE_TABLE)
  // The day that is open is kept in the address, so that a reminder in the bell can lead to it.
  const [params, setParams] = useSearchParams()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const opener = useRef<HTMLElement | null>(null)

  const thisMonth = todayInManila().slice(0, 7)
  const asked = params.get('month')
  const month = isMonth(asked) ? asked : thisMonth
  const query = useQuery({ queryKey: myMonthKey(month), queryFn: () => myCalendarApi.month(month) })
  const data = query.data
  const openDay = dialog ? undefined : data?.days.find((day) => day.date === params.get('day'))

  const go = (next: string, day?: string) => setParams(day ? { month: next, day } : { month: next }, { replace: true })
  const refresh = () => queryClient.invalidateQueries({ queryKey: CALENDAR_KEY })

  /** Opens a window in place of the day's, if that was open. */
  function open(next: Dialog, from?: HTMLElement) {
    if (from) opener.current = from
    setDialog(next)
    if (params.has('day')) go(month)
  }
  function done(message: string) {
    setDialog(null)
    notify.endUndo()
    notify.success(message)
    void refresh()
  }
  const openEntry = (entry: MyEntry, from?: HTMLElement) => open({ kind: 'form', entryKind: entry.kind, entry, date: entry.date }, from)
  const add = (entryKind: EntryKind, date: string, from?: HTMLElement) => open({ kind: 'form', entryKind, entry: null, date }, from)

  const move = useMutation({
    mutationFn: ({ entry, to }: { entry: MyEntry; to: string; undoing?: boolean }) => myCalendarApi.save(entry.id, { ...inputOf(entry), date: to }),
    // It is on its new day at once; if the save fails, the refresh puts it back.
    onMutate: async ({ entry, to }) => {
      const key = myMonthKey(entry.date.slice(0, 7))
      await queryClient.cancelQueries({ queryKey: key })
      queryClient.setQueryData<MyMonth>(key, (now) => now && { ...now, entries: now.entries.map((e) => (e.id === entry.id ? { ...e, date: to, firstDate: to } : e)) })
    },
    onSuccess: (_, { entry, to, undoing }) => {
      if (!undoing) notify.withUndo(`Moved to ${formatDay(to)}.`, () => move.mutate({ entry, to: entry.date, undoing: true }))
    },
    onError: (error) => notify.error(saveFailure(error, [], 'Could not move it. Please try again.').formMessage ?? ''),
    onSettled: refresh,
  })

  const viewProps = { onOpenDay: (date: string, from: HTMLElement) => ((opener.current = from), go(month, date)), onOpenEntry: openEntry }

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>My Calendar</h1>
        <div className="row">
          {(['Note', 'Reminder'] as const).map((kind) => (
            <button
              key={kind}
              type="button"
              className={kind === 'Reminder' ? 'btn btn-primary' : 'btn'}
              disabled={!data}
              onClick={(event) => add(kind, month === thisMonth ? (data?.today ?? '') : '', event.currentTarget)}
            >
              Add {kind.toLowerCase()}
            </button>
          ))}
        </div>
      </div>

      <div className="cal-toolbar">
        <ul className="my-legend" aria-label="What the colors mean">
          {legend.map(({ mark, label }) => (
            <li key={mark}>
              <span className={`my-legend__mark my-legend__mark--${mark}`}>
                <MarkIcon mark={mark} />
              </span>
              {label}
            </li>
          ))}
        </ul>
        <MonthNav month={month} thisMonth={thisMonth} lastMonth="2099-12" onGo={go} />
      </div>

      <FirstLoad pending={query.isPending} label={`Loading ${monthLabel(month)}…`} framed shapes={<MonthShapes month={month} today={todayInManila()} wide={wide} />}>
        {query.isError && (
          <div role="alert" className="alert alert--error">
            Could not load your calendar. Please try again.
          </div>
        )}
        {data && (
          <>
            <p className="muted">
              Only you can see your reminders and notes.
              {wide && data.entries.some((entry) => canDrag(entry, data.today)) && ' Drag one to another day to move it.'}
            </p>
            {wide ? <MyMonthGrid data={data} {...viewProps} onMove={(entry, to) => move.mutate({ entry, to })} /> : <MyDayList data={data} {...viewProps} />}
          </>
        )}
      </FirstLoad>

      <Presence>
        {data && openDay && (
          <MyDayModal
            key={openDay.date}
            day={openDay}
            entries={data.entries.filter((entry) => entry.date === openDay.date)}
            today={data.today}
            returnFocusTo={opener}
            onOpenEntry={openEntry}
            onAdd={add}
            onClose={() => go(month)}
          />
        )}
      </Presence>
      <Presence>
        {data && dialog?.kind === 'form' && (
          <EntryModal
            kind={dialog.entryKind}
            entry={dialog.entry}
            date={dialog.date}
            month={month}
            today={data.today}
            defaultDaysBefore={data.defaultDaysBefore}
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onSaved={(saved) => done(`${saved.kind} saved for ${formatDay(saved.date)}.`)}
            onDelete={(entry) => setDialog({ kind: 'delete', entry })}
          />
        )}
      </Presence>
      <Presence>
        {dialog?.kind === 'delete' && <DeleteEntryModal entry={dialog.entry} returnFocusTo={opener} onClose={() => setDialog(null)} onDeleted={done} />}
      </Presence>
    </div>
  )
}
