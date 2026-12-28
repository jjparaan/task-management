import { useMutation } from '@tanstack/react-query'
import type { RefObject } from 'react'
import { calendarApi } from './api'
import { clearable } from './clearable'
import { monthLabel } from '@/shared/lib/month'
import type { Calendar } from './types'
import { ApiError } from '@/shared/api/client'
import { ConfirmModal } from '@/shared/components/ConfirmModal'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  calendar: Calendar
  returnFocusTo: RefObject<HTMLElement | null>
  /** The month is not what was shown: loads it again, so that the numbers here are right. */
  onStale: () => Promise<unknown>
  onClose: () => void
  onCleared: () => void
}

const plural = (count: number, one: string) => `${count} ${count === 1 ? one : `${one}s`}`

/** Says how much goes before it takes everyone off the days after today. */
export function ClearMonthModal({ calendar, returnFocusTo, onStale, onClose, onCleared }: Props) {
  const { assignments, days, byHand } = clearable(calendar)
  const month = monthLabel(calendar.month)
  const clear = useMutation({
    mutationFn: () => calendarApi.clearMonth(calendar.teamId, calendar.month, assignments),
    onSuccess: onCleared,
    onError: async (error) => {
      if (error instanceof ApiError && error.status === 409) await onStale()
    },
  })

  return (
    <ConfirmModal
      title={`Clear ${month}?`}
      action="Clear month"
      busy={clear.isPending}
      disabled={assignments === 0}
      error={clear.isError ? saveFailure(clear.error, [], 'Could not clear the month. Please try again.').formMessage : null}
      returnFocusTo={returnFocusTo}
      onConfirm={() => clear.mutate()}
      onClose={onClose}
    >
      {assignments === 0 ? (
        <p>Nobody is assigned after today in this month.</p>
      ) : (
        <p>
          This removes <strong>{plural(assignments, 'assignment')}</strong> on {plural(days, 'day')} for {calendar.teamName}
          {byHand > 0 && `, including ${byHand} set by hand`}. It cannot be undone.
        </p>
      )}
      <p className="muted">Today and earlier days stay, and so do days off and holidays.</p>
    </ConfirmModal>
  )
}
