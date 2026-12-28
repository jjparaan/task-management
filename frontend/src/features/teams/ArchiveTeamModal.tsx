import { useMutation } from '@tanstack/react-query'
import type { RefObject } from 'react'
import { teamsApi } from './api'
import type { Team } from './types'
import { ConfirmModal } from '@/shared/components/ConfirmModal'
import { Modal } from '@/shared/components/Modal'
import { saveFailure } from '@/shared/lib/saveFailure'

interface Props {
  team: Team
  returnFocusTo: RefObject<HTMLElement | null>
  onClose: () => void
  onArchived: () => void
}

/** Confirms archiving a team, or says why it cannot be done yet. */
export function ArchiveTeamModal({ team, returnFocusTo, onClose, onArchived }: Props) {
  const archive = useMutation({ mutationFn: () => teamsApi.archive(team.id), onSuccess: onArchived })

  if (team.members.length > 0) {
    return (
      <Modal labelledBy="archive-heading" returnFocusTo={returnFocusTo} onClose={onClose}>
        <div className="stack">
          <h2 id="archive-heading">{team.name} still has members</h2>
          <p>
            Move its {team.members.length === 1 ? 'member' : `${team.members.length} members`} to another team first. Then you can archive it.
          </p>
          <div className="row row--actions">
            <button type="button" className="btn" onClick={onClose}>
              Close
            </button>
          </div>
        </div>
      </Modal>
    )
  }

  return (
    <ConfirmModal
      title={`Archive ${team.name}?`}
      action="Archive team"
      busy={archive.isPending}
      error={archive.isError ? saveFailure(archive.error, [], 'Could not archive the team. Please try again.').formMessage : null}
      returnFocusTo={returnFocusTo}
      onConfirm={() => archive.mutate()}
      onClose={onClose}
    >
      <p>Its schedule is closed and it can no longer be chosen. Its history is kept, and you can restore it later.</p>
    </ConfirmModal>
  )
}
