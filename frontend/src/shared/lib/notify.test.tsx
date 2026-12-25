import { act, render, screen } from '@testing-library/react'
import { toast } from 'sonner'
import { describe, expect, it, vi } from 'vitest'
import { AppToaster } from '@/shared/components/AppToaster'
import { notify } from './notify'

describe('notify', () => {
  it('lets success and warning fade but keeps an error until it is closed', () => {
    const success = vi.spyOn(toast, 'success')
    const warning = vi.spyOn(toast, 'warning')
    const error = vi.spyOn(toast, 'error')

    notify.success('Done.')
    notify.warning('Careful.')
    notify.error('Broke.')

    expect(success).toHaveBeenCalledWith('Done.')
    expect(warning).toHaveBeenCalledWith('Careful.', { duration: 8000, closeButton: true })
    expect(error).toHaveBeenCalledWith('Broke.', { duration: Infinity, closeButton: true })
  })

  it('shows the message in a region named Messages', async () => {
    render(<AppToaster />)

    act(() => void notify.error('Broke.'))

    expect(await screen.findByText('Broke.')).toBeInTheDocument()
    expect(screen.getByRole('region', { name: /^Messages/ })).toBeInTheDocument()
  })
})
