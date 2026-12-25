import { useMutation, useQuery } from '@tanstack/react-query'
import { useState } from 'react'
import type { RefObject } from 'react'
import { HOLIDAYS_KEY, holidaysApi } from './api'
import { FirstLoad } from '@/shared/components/FirstLoad'
import { Modal } from '@/shared/components/Modal'
import { Shape } from '@/shared/components/Shapes'
import { formatDateOnly } from '@/shared/lib/format'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  year: number
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onAdded: (count: number) => void
}

/** Lists the holidays that fall on known dates every year, to untick any that do not apply and add the rest at once. */
export function UsualHolidaysModal({ year, returnFocusTo, onClose, onAdded }: Props) {
  const usual = useQuery({ queryKey: [...HOLIDAYS_KEY, 'usual', year], queryFn: () => holidaysApi.usual(year), staleTime: 0 })
  const [unticked, setUnticked] = useState<ReadonlySet<string>>(new Set())
  const chosen = (usual.data ?? []).filter((h) => !h.alreadyListed && !unticked.has(h.date))

  const add = useMutation({
    mutationFn: () => holidaysApi.addAll(chosen.map(({ date, name }) => ({ date, name }))),
    onSuccess: ({ added }) => onAdded(added),
  })

  function toggle(date: string) {
    const next = new Set(unticked)
    if (!next.delete(date)) next.add(date)
    setUnticked(next)
  }

  return (
    <Modal labelledBy="usual-heading" returnFocusTo={returnFocusTo} onClose={() => !add.isPending && onClose()}>
      <div className="stack">
        <h2 id="usual-heading">Usual holidays in {year}</h2>
        <p className="muted">Check these against the yearly proclamation. Eid&apos;l Fitr, Eid&apos;l Adha and special declarations are not listed; add them once they are announced.</p>
        {(add.isError || usual.isError) && (
          <div role="alert" className="alert alert--error">
            {add.isError
              ? saveFailure(add.error, [], 'Could not add the holidays. Please try again.').formMessage
              : 'Could not load the usual holidays. Please try again.'}
          </div>
        )}
        <FirstLoad
          pending={usual.isPending}
          label="Loading…"
          shapes={
            <ul className="people__list people__list--tall">
              {Array.from({ length: 14 }, (_, row) => (
                <li key={row} className="people__row people__row--shape">
                  <Shape width="55%" />
                  <Shape width="4.5rem" />
                </li>
              ))}
            </ul>
          }
        >
          {usual.data && (
            <ul className="people__list people__list--tall" aria-label={`Usual holidays in ${year}`}>
              {usual.data.map((holiday) => (
                <li key={holiday.date} className="people__row">
                  <input
                    id={`usual-${holiday.date}`}
                    type="checkbox"
                    checked={!holiday.alreadyListed && !unticked.has(holiday.date)}
                    disabled={holiday.alreadyListed}
                    aria-describedby={`usual-${holiday.date}-note`}
                    onChange={() => toggle(holiday.date)}
                  />
                  <label htmlFor={`usual-${holiday.date}`}>{holiday.name}</label>
                  <span id={`usual-${holiday.date}-note`} className="people__note">
                    {formatDateOnly(holiday.date)}
                    {holiday.alreadyListed && ', already listed'}
                  </span>
                </li>
              ))}
            </ul>
          )}
        </FirstLoad>
        <div className="row row--actions">
          <button type="button" className="btn" onClick={onClose} disabled={add.isPending}>
            Cancel
          </button>
          <button type="button" className="btn btn-primary" onClick={() => add.mutate()} disabled={add.isPending || chosen.length === 0}>
            {chosen.length === 0 ? 'Add holidays' : `Add ${chosen.length} ${chosen.length === 1 ? 'holiday' : 'holidays'}`}
          </button>
        </div>
      </div>
    </Modal>
  )
}
