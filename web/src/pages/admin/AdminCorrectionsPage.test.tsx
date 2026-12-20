import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import { useCurrentEvent, useEventCorrections, useReviewCorrection } from '../../api/queries'
import { AdminCorrectionsPage } from './AdminCorrectionsPage'

vi.mock('../../api/queries', () => ({ useCurrentEvent: vi.fn(), useEventCorrections: vi.fn(), useReviewCorrection: vi.fn() }))

const waiting: Schema<'CorrectionDto'> = {
  id: 5,
  stageId: 100,
  stageNumber: 2,
  stageName: 'Hill',
  teamId: 7,
  team: 'Canal Path AC',
  status: 'Pending',
  current: { bibNumber: 30, runner: 'Alex Smith', time: '00:42:15', didNotFinish: false },
  proposed: { bibNumber: 31, runner: 'Sam Sample', time: '00:44:02', didNotFinish: false },
  note: 'We swapped legs',
  requestedBy: 'captain@example.com',
  requestedAt: '2027-05-15T10:00:00Z',
  reviewedBy: null,
  reviewedAt: null,
  reviewNote: null,
}

function setup(corrections: Schema<'CorrectionDto'>[]) {
  const mutate = vi.fn()
  vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1, name: 'Green Belt Relay 2027' }, isPending: false, isError: false } as never)
  vi.mocked(useEventCorrections).mockReturnValue({ data: corrections, isPending: false, isError: false } as never)
  vi.mocked(useReviewCorrection).mockReturnValue({ mutate, isPending: false, error: null, variables: undefined } as never)
  render(<RouterProvider router={createMemoryRouter([{ path: '/', element: <AdminCorrectionsPage /> }])} />)
  return mutate
}

describe('AdminCorrectionsPage', () => {
  it('shows what the captain says beside the result now, and approves it', async () => {
    const mutate = setup([waiting])
    expect(screen.getByText('Alex Smith (bib 30), 0:42:15')).toBeInTheDocument()
    expect(screen.getByText('Sam Sample (bib 31), 0:44:02')).toBeInTheDocument()
    expect(screen.getByText('“We swapped legs”')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: /^Approve ?Canal/ }))
    expect(mutate).toHaveBeenCalledWith({ id: 5, approve: true })
  })

  it('rejects it with a reason for the captain', async () => {
    const mutate = setup([waiting])
    await userEvent.click(screen.getByRole('button', { name: /^Don.t approve ?Canal/ }))
    await userEvent.type(screen.getByLabelText('Reason for the captain'), 'The finish clock says 42:15')
    await userEvent.click(screen.getByRole('button', { name: /^Don.t approve$/ }))
    expect(mutate).toHaveBeenCalledWith({ id: 5, approve: false, reason: 'The finish clock says 42:15' })
  })

  it('says when nothing is waiting', () => {
    setup([])
    expect(screen.getByText('No corrections waiting.')).toBeInTheDocument()
  })
})
