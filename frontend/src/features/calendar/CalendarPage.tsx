import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useRef, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { CALENDAR_KEY, calendarApi, calendarKey } from './api'
import { AutoAssignModal } from './AutoAssignModal'
import { CalendarDayList } from './CalendarDayList'
import { CalendarGrid } from './CalendarGrid'
import { CalendarShapes } from './CalendarShapes'
import { ClearMonthModal } from './ClearMonthModal'
import { DayModal } from './DayModal'
import { DaysOffModal } from './DaysOffModal'
import { addMonths, isMonth, monthLabel } from './month'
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

interface Preview {
  teamId: string
  options: AutoAssignOptions
  plan: Plan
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
  const shown = preview && preview.teamId === team?.id && preview.options.month === month ? preview : null

  const refresh = () => void queryClient.invalidateQueries({ queryKey: CALENDAR_KEY })
  const show = (teamId: string, nextMonth: string) => setParams({ team: teamId, month: nextMonth }, { replace: true })

  function go(teamId: string, nextMonth: string) {
    if (shown && shown.plan.added.length + shown.plan.removed.length > 0) setDialog({ kind: 'leave', teamId, month: nextMonth })
    else {
      setPreview(null)
      show(teamId, nextMonth)
    }
  }

  const savePlan = useMutation({
    mutationFn: ({ teamId, options, plan }: Preview) => calendarApi.savePlan(teamId, options, plan.fingerprint),
    onSuccess: async (_, { teamId, options }) => {
      refresh()
      // The plan stays until the saved month is here (joining the request just started). Without it the old days would show in between.
      await queryClient.refetchQueries({ queryKey: calendarKey(teamId, options.month), exact: true }, { cancelRefetch: false })
      setPreview(null)
      notify.success('Plan saved.')
    },
    onError: async (error, current) => {
      if (!(error instanceof ApiError) || error.status !== 409) {
        notify.error(saveFailure(error, [], 'Could not save the plan. Please try again.').formMessage ?? '')
        return
      }
      // The calendar changed since the preview: show a new plan in place of the old one, on fresh days.
      try {
        const [plan] = await Promise.all([calendarApi.preview(current.teamId, current.options), queryClient.invalidateQueries({ queryKey: CALENDAR_KEY })])
        setPreview({ ...current, plan, message: error.message })
      } catch (again) {
        setPreview(null)
        notify.error(saveFailure(again, [], 'The calendar changed and a new plan could not be made. Please try again.').formMessage ?? '')
      }
    },
  })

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
  const viewProps = { meId: user?.id, preview: shown?.plan ?? null }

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

      {shown && (
        <PreviewBar
          month={month}
          plan={shown.plan}
          message={shown.message}
          busy={savePlan.isPending}
          onSave={() => savePlan.mutate(shown)}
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
            <CalendarView wide={wide} calendar={calendar} {...viewProps} onOpenDay={(day, from) => open({ kind: 'day', day }, from)} />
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
              setPreview({ teamId: calendar.teamId, options, plan, message: null })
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

function CalendarView({ wide, ...props }: { wide: boolean; calendar: Calendar; meId: string | undefined; preview: Plan | null; onOpenDay: (day: CalendarDay, opener: HTMLElement) => void }) {
  return wide ? <CalendarGrid {...props} /> : <CalendarDayList {...props} />
}
