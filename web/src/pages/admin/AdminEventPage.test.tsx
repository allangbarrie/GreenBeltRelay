import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { useEvents, useResultsSheet, useSetPenalties, useStages } from '../../api/queries'
import { AdminEventPage } from './AdminEventPage'

const idle = { mutate: vi.fn(), isPending: false, isSuccess: false, error: null }
vi.mock('../../api/queries', () => ({
  useEvents: vi.fn(),
  useStages: vi.fn(),
  useResultsSheet: vi.fn(),
  useSetPenalties: vi.fn(),
  useCopyStages: () => idle,
  useDeleteEvent: () => idle,
  useSetResultsSheet: () => idle,
  useUpdateEvent: () => idle,
}))

const event = {
  id: 1,
  name: 'Relay 2027',
  year: 2027,
  startDate: '2027-05-15',
  penalties: { earlyStartSeconds: 1, didNotFinishSeconds: 2, noRunnerSeconds: 3 },
}

function renderPage() {
  const mutate = vi.fn()
  vi.mocked(useEvents).mockReturnValue({ data: [event], isPending: false, isError: false } as never)
  vi.mocked(useStages).mockReturnValue({ data: [], isPending: false, isError: false } as never)
  vi.mocked(useResultsSheet).mockReturnValue({ data: { url: null, serviceAccountEmail: null }, isPending: false, isError: false } as never)
  vi.mocked(useSetPenalties).mockReturnValue({ ...idle, mutate } as never)
  const router = createMemoryRouter([{ path: '/admin/events/:eventId', element: <AdminEventPage /> }], {
    initialEntries: ['/admin/events/1'],
  })
  render(<RouterProvider router={router} />)
  return mutate
}

describe('AdminEventPage penalties', () => {
  it('shows the current penalties and saves new ones', async () => {
    const mutate = renderPage()
    await userEvent.click(screen.getByText('Penalties (+1s, +2s, +3s)'))

    const dnf = screen.getByLabelText(/Did not finish/)
    await userEvent.clear(dnf)
    await userEvent.type(dnf, '20')
    await userEvent.click(screen.getByRole('button', { name: 'Save penalties' }))

    expect(mutate).toHaveBeenCalledWith({ earlyStartSeconds: 1, didNotFinishSeconds: 20, noRunnerSeconds: 3 })
  })

  it('warns when they are out of the usual order, and refuses ones that are not whole seconds', async () => {
    renderPage()
    await userEvent.click(screen.getByText(/^Penalties/))

    const early = screen.getByLabelText(/Early starter/)
    await userEvent.clear(early)
    await userEvent.type(early, '5')
    expect(screen.getByText(/Usually each is bigger than the one before/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save penalties' })).toBeEnabled()

    await userEvent.clear(early)
    expect(screen.getByRole('button', { name: 'Save penalties' })).toBeDisabled()
  })
})
