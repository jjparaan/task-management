import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { StrictMode, useState } from 'react'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { Modal } from './Modal'
import { Presence } from './Presence'

/** A dialog with something typed in it, and a question that takes its place. */
function Editor({ name, onClose }: { name: string; onClose: () => void }) {
  const [asking, setAsking] = useState(false)
  if (asking)
    return (
      <Modal key="question" labelledBy="question" onClose={onClose}>
        <h2 id="question">Sure?</h2>
        <button onClick={onClose}>Yes</button>
      </Modal>
    )
  return (
    <Modal labelledBy="title" onClose={onClose}>
      <h2 id="title">Edit {name}</h2>
      <input aria-label="Note" />
      <button onClick={onClose}>Close</button>
      <button onClick={() => setAsking(true)}>Ask</button>
    </Modal>
  )
}

function Page() {
  const [name, setName] = useState<string | null>(null)
  return (
    <>
      <button onClick={() => setName('Ana')}>Edit Ana</button>
      <button onClick={() => setName('Ben')}>Edit Ben</button>
      <Presence>{name && <Editor name={name} onClose={() => setName(null)} />}</Presence>
    </>
  )
}

const backdrop = () => document.querySelector<HTMLElement>('.modal-backdrop')
const renderPage = () =>
  render(
    <StrictMode>
      <Page />
    </StrictMode>,
  )

describe('Modal in a Presence', () => {
  it('goes at once when nothing is animated', async () => {
    const user = userEvent.setup()
    renderPage()
    await user.click(screen.getByRole('button', { name: 'Edit Ana' }))
    await user.click(screen.getByRole('button', { name: 'Close' }))
    expect(backdrop()).toBeNull()
  })

  it('grows from the button that opened it', async () => {
    const user = userEvent.setup()
    renderPage()
    await user.click(screen.getByRole('button', { name: 'Edit Ana' }))
    expect(screen.getByRole('dialog')).toHaveAttribute('data-grows')
    expect(backdrop()).toHaveAttribute('data-opening')
  })

  it('takes the place of another dialog without fading the page in again', async () => {
    const user = userEvent.setup()
    renderPage()
    await user.click(screen.getByRole('button', { name: 'Edit Ana' }))
    await user.click(screen.getByRole('button', { name: 'Ask' }))
    expect(screen.getByRole('dialog', { name: 'Sure?' })).not.toHaveAttribute('data-grows')
    expect(backdrop()).not.toHaveAttribute('data-opening')
  })

  describe('while its closing animation runs', () => {
    let finish: () => void

    beforeEach(() => {
      const finished = new Promise<void>((resolve) => {
        finish = resolve
      })
      Object.assign(HTMLElement.prototype, { getAnimations: () => [{ finished }] })
    })
    afterEach(() => {
      Reflect.deleteProperty(HTMLElement.prototype, 'getAnimations')
    })

    it('stays as it was but cannot be used, and focus and scrolling are back already', async () => {
      const user = userEvent.setup()
      renderPage()
      await user.click(screen.getByRole('button', { name: 'Edit Ana' }))
      expect(document.body.style.overflow).toBe('hidden')
      await user.type(screen.getByLabelText('Note'), 'late')
      await user.click(screen.getByRole('button', { name: 'Close' }))

      expect(backdrop()).toHaveClass('modal-backdrop--closing')
      expect(backdrop()).toHaveAttribute('inert')
      expect(backdrop()).toHaveTextContent('Edit Ana')
      expect(screen.getByLabelText('Note')).toHaveValue('late')
      expect(screen.getByRole('button', { name: 'Edit Ana' })).toHaveFocus()
      expect(document.body.style.overflow).toBe('')

      await act(async () => finish())
      expect(backdrop()).toBeNull()
    })

    it('starts afresh when another one opens meanwhile', async () => {
      const user = userEvent.setup()
      renderPage()
      await user.click(screen.getByRole('button', { name: 'Edit Ana' }))
      await user.type(screen.getByLabelText('Note'), 'late')
      await user.click(screen.getByRole('button', { name: 'Close' }))
      await user.click(screen.getByRole('button', { name: 'Edit Ben' }))

      expect(screen.getByRole('dialog', { name: 'Edit Ben' })).toBeInTheDocument()
      expect(screen.getByLabelText('Note')).toHaveValue('')
      expect(backdrop()).not.toHaveAttribute('inert')
      await act(async () => finish())
      expect(screen.getByRole('dialog', { name: 'Edit Ben' })).toBeInTheDocument()
    })
  })
})
