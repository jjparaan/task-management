import { useMutation } from '@tanstack/react-query'
import type { RefObject } from 'react'
import { holidaysApi } from './api'
import type { Holiday } from './types'
import { ConfirmModal } from '@/shared/components/ConfirmModal'
import { formatDay } from '@/shared/lib/format'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  holiday: Holiday
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onDeleted: () => void
}

export function DeleteHolidayModal({ holiday, returnFocusTo, onClose, onDeleted }: Props) {
  const remove = useMutation({ mutationFn: () => holidaysApi.remove(holiday.id), onSuccess: onDeleted })
  return (
    <ConfirmModal
      title={`Delete ${holiday.name}?`}
      action="Delete holiday"
      busy={remove.isPending}
      error={remove.isError ? saveFailure(remove.error, [], 'Could not delete the holiday. Please try again.').formMessage : null}
      returnFocusTo={returnFocusTo}
      onConfirm={() => remove.mutate()}
      onClose={onClose}
    >
      <p>{formatDay(holiday.date)} becomes an ordinary day in the Scheduler and My Calendar. People already assigned that day stay.</p>
    </ConfirmModal>
  )
}
