import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useMemo, useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { CALENDAR_KEY, calendarApi, calendarKey } from './api'
import { AutoAssignModal } from './AutoAssignModal'
import { CalendarDayList } from './CalendarDayList'
import { CalendarGrid } from './CalendarGrid'
import type { CalendarViewProps, Moving } from './CalendarGrid'
import { CalendarShapes } from './CalendarShapes'
import { ClearMonthModal } from './ClearMonthModal'
import { DayModal } from './DayModal'
import { DaysOffModal } from './DaysOffModal'
import { addMonths, isMonth, monthLabel } from './month'
import { canPick, draftOf, dropCheck, notesOf } from './moves'
import type { Draft, Move } from './moves'
import { PreviewBar } from './PreviewBar'
import { TotalsTable } from './TotalsTable'
import { UnexpectedLeaveModal } from './UnexpectedLeaveModal'
import type { AutoAssignOptions, Calendar, CalendarDay, Plan } from './types'
import { useAuth } from '@/features/auth'
import { ApiError } from '@/shared/api/client'
import { ConfirmModal } from '@/shared/components/ConfirmModal'
import { SelectFilter } from '@/shared/components/FilterBar'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Presence } from '@/shared/components/Presence'
import { Shape } from '@/shared/components/Shapes'
import { formatDateOnly, todayInManila } from '@/shared/lib/format'
import { notify } from '@/shared/lib/notify'
import { saveFailure } from '@/shared/lib/saveFailure'
import { useMediaQuery, WIDE_TABLE } from '@/shared/lib/useMediaQuery'

/** Changes on screen that are not saved yet: a plan from auto-assign, names moved by hand, or both. */
interface Preview {
  teamId: string
  month: string
  auto: { options: AutoAssignOptions; plan: Plan } | null
  moves: Move[]
  message: string | null
}

type Dialog = { kind: 'day'; day: CalendarDay } | { kind: 'off' } | { kind: 'unexpected' } | { kind: 'auto' } | { kind: 'clear' } | { kind: 'leave'; teamId: string; month: string }

const Arrow = ({ back }: { back?: boolean }) => (
  <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false">
    <path d={back ? 'M15 6l-6 6 6 6' : 'M9 6l6 6-6 6'} stroke="currentColor" strokeWidth="2.25" strokeLinecap="round" strokeLinejoin="round" fill="none" />
  </svg>
)

/** A team's month. Everyone sees who is available; those who manage the team change days, record days off and auto-assign. */
export function CalendarPage() {
  const { user, can } = useAuth()
  const queryClient = useQueryClient()
  const wide = useMediaQuery(WIDE_TABLE)
  const [params, setParams] = useSearchParams()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const [preview, setPreview] = useState<Preview | null>(null)
  const opener = useRef<HTMLElement | null>(null)

  const teams = useQuery({ queryKey: [...CALENDAR_KEY, 'teams'], queryFn: calendarApi.teams })
  const team = teams.data?.find((t) => t.id === params.get('team')) ?? teams.data?.find((t) => t.isMine) ?? teams.data?.[0]
  const today = todayInManila()
  const thisMonth = today.slice(0, 7)
  const asked = params.get('month')
  const month = isMonth(asked) ? asked : thisMonth
  const query = useQuery({ queryKey: calendarKey(team?.id, month), queryFn: () => calendarApi.month(team!.id, month), enabled: team !== undefined })
  const calendar = query.data

  // A plan belongs to one team and month: with another on screen (the browser's Back) it is not shown.
  const shown = preview && preview.teamId === team?.id && preview.month === month ? preview : null
  const draft = useMemo(() => (shown && calendar ? draftOf(calendar, shown.auto?.plan ?? null, shown.moves) : null), [shown, calendar])
  const unsaved = draft !== null && draft.plan.added.length + draft.plan.removed.length > 0

  const refresh = () => void queryClient.invalidateQueries({ queryKey: CALENDAR_KEY })
  const show = (teamId: string, nextMonth: string) => setParams({ team: teamId, month: nextMonth }, { replace: true })

  function go(teamId: string, nextMonth: string) {
    if (unsaved) setDialog({ kind: 'leave', teamId, month: nextMonth })
    else {
      setPreview(null)
      show(teamId, nextMonth)
    }
  }

  const savePlan = useMutation({
    mutationFn: async ({ teamId, auto, days, lines }: Preview & Pick<Draft, 'days' | 'lines'>) => {
      if (auto) await calendarApi.savePlan(teamId, auto.options, auto.plan.fingerprint, days, notesOf(lines))
      else await calendarApi.saveDays(teamId, days, notesOf(lines))
    },
    onSuccess: async (_, { teamId, month }) => {
      refresh()
      // The plan stays until the saved month is here (joining the request just started). Without it the old days would show in between.
      await queryClient.refetchQueries({ queryKey: calendarKey(teamId, month), exact: true }, { cancelRefetch: false })
      setPreview(null)
      notify.success('Plan saved.')
    },
    onError: async (error, current) => {
      const message = saveFailure(error, [], 'Could not save the plan. Please try again.').formMessage ?? ''
      const { teamId, month, auto, moves } = current
      if (!(error instanceof ApiError) || (error.status !== 409 && error.status !== 400)) return notify.error(message)
      // A move the server will not take, such as onto a day someone has in another team: it says which.
      if (error.status === 400) return setPreview({ teamId, month, auto, moves, message })
      // The calendar changed meanwhile: show a new plan in place of the old one, on fresh days, with the moves that still fit.
      try {
        const [plan] = await Promise.all([auto && calendarApi.preview(teamId, auto.options), queryClient.invalidateQueries({ queryKey: CALENDAR_KEY })])
        const fresh = queryClient.getQueryData<Calendar>(calendarKey(teamId, month))
        const fits = auto !== null || (fresh !== undefined && draftOf(fresh, null, moves).moved > 0)
        setPreview(fits ? { teamId, month, auto: auto && plan && { ...auto, plan }, moves, message } : null)
        if (!fits) notify.warning('Someone else changed this calendar, and your moves no longer fit.')
      } catch (again) {
        setPreview(null)
        notify.error(saveFailure(again, [], 'The calendar changed and a new plan could not be made. Please try again.').formMessage ?? '')
      }
    },
  })

  /** Puts these moves on screen in place of the ones there. Without a plan, moves that cancel out leave nothing to save. */
  function setMoves(moves: Move[]) {
    if (!calendar) return
    const auto = shown?.auto ?? null
    const keep = auto !== null || draftOf(calendar, null, moves).moved > 0
    setPreview(keep ? { teamId: calendar.teamId, month: calendar.month, auto, moves, message: null } : null)
  }

  const open = (next: Dialog, from: HTMLElement) => {
    opener.current = from
    setDialog(next)
  }

  if (teams.isError)
    return (
      <Shell>
        <div role="alert" className="alert alert--error">
          Could not load your teams. Please try again.
        </div>
      </Shell>
    )
  // No month yet: someone without a team would see it flash by.
  if (teams.isPending)
    return (
      <Shell>
        <FirstLoad pending label="Loading the calendar…" shapes={<Shape width="16rem" />} />
      </Shell>
    )
  if (!team)
    return (
      <Shell>
        {can('teams') ? (
          <p>
            There are no teams yet. <Link to="/teams">Add a team</Link> to start its calendar.
          </p>
        ) : (
          <p>You are not in a team yet. Ask your PM to add you.</p>
        )}
      </Shell>
    )

  // Before the month is there, the team says whether the buttons belong; they stay in place and wait for it.
  const manages = (calendar?.canManage ?? team.canManage) && !shown
  const ahead = month >= (calendar?.today.slice(0, 7) ?? thisMonth)
  const lastMonth = calendar?.lastDay.slice(0, 7)
  const viewProps = { meId: user?.id, preview: draft?.plan ?? null }
  const moving: Moving | undefined =
    calendar?.canManage && !savePlan.isPending
      ? {
          canPick: (picked) => canPick(calendar, picked),
          check: (held) => dropCheck(calendar, shown?.auto?.plan ?? null, shown?.moves ?? [], held),
          onMove: (move) => setMoves([...(shown?.moves ?? []), move]),
        }
      : undefined
  const canMove = wide && calendar !== undefined && calendar.days.some((day) => day.people.some((p) => canPick(calendar, { userId: p.userId, from: day.date })))

  return (
    <div className="stack">
      <div className="row row--between">
        <h1>Calendar</h1>
        {manages && (
          <div className="row">
            {ahead && (
              <button
                type="button"
                className="btn"
                aria-label={`Clear ${monthLabel(month)}`}
                disabled={!calendar}
                onClick={(event) => open({ kind: 'clear' }, event.currentTarget)}
              >
                Clear
              </button>
            )}
            <button type="button" className="btn" disabled={!calendar} onClick={(event) => open({ kind: 'off' }, event.currentTarget)}>
              Add days off
            </button>
            {ahead && (
              <button type="button" className="btn" disabled={!calendar} onClick={(event) => open({ kind: 'unexpected' }, event.currentTarget)}>
                Add unexpected leave
              </button>
            )}
            {ahead && (
              <button type="button" className="btn btn-primary" disabled={!calendar} onClick={(event) => open({ kind: 'auto' }, event.currentTarget)}>
                Auto-assign
              </button>
            )}
          </div>
        )}
      </div>

      <div className="cal-toolbar">
        {teams.data.length > 1 ? (
          <SelectFilter
            id="calendar-team"
            label="Team"
            value={team.id}
            onChange={(teamId) => go(teamId, month)}
            options={teams.data.map((t) => ({ value: t.id, label: t.name }))}
          />
        ) : (
          <p className="cal-toolbar__team">{team.name}</p>
        )}
        <div className="cal-toolbar__month">
          {/* First, so that the arrows stay where they are when it appears. */}
          {month !== thisMonth && (
            <button type="button" className="btn cal-toolbar__today" onClick={() => go(team.id, thisMonth)}>
              This month
            </button>
          )}
          <button type="button" className="btn cal-toolbar__arrow" aria-label="Previous month" title="Previous month" disabled={month <= '2000-01'} onClick={() => go(team.id, addMonths(month, -1))}>
            <Arrow back />
          </button>
          <h2 aria-live="polite">{monthLabel(month)}</h2>
          <button
            type="button"
            className="btn cal-toolbar__arrow"
            aria-label="Next month"
            title="Next month"
            disabled={lastMonth !== undefined && month >= lastMonth}
            onClick={() => go(team.id, addMonths(month, 1))}
          >
            <Arrow />
          </button>
        </div>
      </div>

      {shown && draft && (
        <PreviewBar
          month={month}
          plan={shown.auto?.plan ?? null}
          draft={draft}
          canMove={wide}
          message={shown.message}
          busy={savePlan.isPending}
          onSave={() => savePlan.mutate({ ...shown, days: draft.days, lines: draft.lines })}
          onUndo={() => setMoves(shown.moves.slice(0, -1))}
          onReason={(index, reason) => setPreview({ ...shown, moves: shown.moves.map((move, i) => (i === index ? { ...move, reason } : move)) })}
          onDiscard={() => setPreview(null)}
        />
      )}

      <FirstLoad pending={query.isPending} label={`Loading ${monthLabel(month)}…`} framed shapes={<CalendarShapes month={month} today={today} wide={wide} />}>
        {query.isError && (
          <div role="alert" className="alert alert--error">
            Could not load the calendar. Please try again.
          </div>
        )}
        {calendar && (
          <>
            {calendar.canManage && !calendar.members.some((member) => member.canAssign) && (
              <p className="alert alert--info">
                {calendar.teamName} has no active members yet. {can('teams') ? <Link to="/teams">Add members</Link> : 'Ask your PM to add members.'}
              </p>
            )}
            {canMove && !shown && <p className="muted">Drag a name to another day to move it, or onto another name to swap them.</p>}
            <CalendarView wide={wide} calendar={calendar} {...viewProps} moving={moving} onOpenDay={(day, from) => open({ kind: 'day', day }, from)} />
            <TotalsTable calendar={calendar} {...viewProps} />
          </>
        )}
      </FirstLoad>

      <Presence>
        {calendar && dialog?.kind === 'day' && (
          <DayModal
            key={dialog.day.date}
            calendar={calendar}
            day={dialog.day}
            returnFocusTo={opener}
            onStale={async () => (await query.refetch()).data}
            onClose={() => setDialog(null)}
            onSaved={() => {
              setDialog(null)
              notify.success(`${formatDateOnly(dialog.day.date)} saved.`)
              refresh()
            }}
          />
        )}
      </Presence>
      <Presence>
        {calendar && dialog?.kind === 'off' && <DaysOffModal calendar={calendar} returnFocusTo={opener} onClose={() => setDialog(null)} onChanged={refresh} />}
      </Presence>
      <Presence>
        {calendar && dialog?.kind === 'unexpected' && (
          <UnexpectedLeaveModal calendar={calendar} returnFocusTo={opener} onClose={() => setDialog(null)} onChanged={refresh} />
        )}
      </Presence>
      <Presence>
        {calendar && dialog?.kind === 'auto' && (
          <AutoAssignModal
            calendar={calendar}
            returnFocusTo={opener}
            onClose={() => setDialog(null)}
            onPlanned={(options, plan) => {
              setDialog(null)
              setPreview({ teamId: calendar.teamId, month: options.month, auto: { options, plan }, moves: [], message: null })
            }}
          />
        )}
      </Presence>
      <Presence>
        {calendar && dialog?.kind === 'clear' && (
          <ClearMonthModal
            calendar={calendar}
            returnFocusTo={opener}
            onStale={() => query.refetch()}
            onClose={() => setDialog(null)}
            onCleared={() => {
              setDialog(null)
              notify.success(`${monthLabel(calendar.month)} cleared.`)
              refresh()
            }}
          />
        )}
      </Presence>
      <Presence>
        {dialog?.kind === 'leave' && (
          <ConfirmModal
            title="Discard this plan?"
            action="Discard plan"
            cancel="Keep looking"
            onConfirm={() => {
              setPreview(null)
              setDialog(null)
              show(dialog.teamId, dialog.month)
            }}
            onClose={() => setDialog(null)}
          >
            <p>The plan for {monthLabel(month)} is not saved.</p>
          </ConfirmModal>
        )}
      </Presence>
    </div>
  )
}

function Shell({ children }: { children: React.ReactNode }) {
  return (
    <div className="stack">
      <div className="row row--between">
        <h1>Calendar</h1>
      </div>
      {children}
    </div>
  )
}

function CalendarView({ wide, moving, ...props }: CalendarViewProps & { wide: boolean; moving: Moving | undefined }) {
  return wide ? <CalendarGrid {...props} moving={moving} /> : <CalendarDayList {...props} />
}
