import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useSendCorrection, useTeam, useTeamCorrections, useTeamResults, useWithdrawCorrection } from '../api/queries'
import { CorrectionPage } from './CorrectionPage'

vi.mock('../api/queries', () => ({
  useTeam: vi.fn(),
  useTeamResults: vi.fn(),
  useTeamCorrections: vi.fn(),
  useSendCorrection: vi.fn(),
  useWithdrawCorrection: vi.fn(),
}))

const team = {
  id: 7,
  eventId: 1,
  name: 'Canal Path AC',
  teamCategoryId: 2,
  teamCategory: 'Mixed',
  bibs: [
    { id: 101, number: 30, runnerId: 900 },
    { id: 102, number: 31, runnerId: 901 },
    { id: 103, number: 32, runnerId: null },
  ],
  runners: [
    { id: 900, firstName: 'Alex', lastName: 'Smith', categoryId: 1, category: 'Senior Men', bibId: 101, bibNumber: 30, earlyStartSaturdayStage: null, earlyStartSundayStage: null },
    { id: 901, firstName: 'Sam', lastName: 'Sample', categoryId: 2, category: 'V40 Women', bibId: 102, bibNumber: 31, earlyStartSaturdayStage: null, earlyStartSundayStage: null },
  ],
  warnings: [],
} satisfies Schema<'TeamDetailDto'>

const stage = {
  stageId: 100,
  stageNumber: 2,
  stageName: 'Hill',
  hasResults: true,
  bibNumber: 30,
  runner: 'Alex Smith',
  runnerCategory: 'Senior Men',
  recordedTime: '00:42:15',
  countedTime: '00:42:15',
  cutoffApplied: false,
  earlyStart: false,
  noRunner: false,
  didNotFinish: false,
  stagePosition: 5,
  stageCategoryPosition: 2,
  stageEntries: 60,
  runningTotal: '01:30:00',
  position: 5,
  categoryPosition: 2,
} satisfies Schema<'TeamStageDto'>

function setup(corrections: Schema<'CorrectionDto'>[] = []) {
  const send = vi.fn()
  const withdraw = vi.fn()
  vi.mocked(useTeam).mockReturnValue({ data: team, isPending: false, isError: false } as never)
  vi.mocked(useTeamResults).mockReturnValue({ data: { stages: [stage] }, isPending: false, isError: false } as never)
  vi.mocked(useTeamCorrections).mockReturnValue({ data: corrections, isPending: false, isError: false } as never)
  vi.mocked(useSendCorrection).mockReturnValue({ mutate: send, isPending: false, error: null } as never)
  vi.mocked(useWithdrawCorrection).mockReturnValue({ mutate: withdraw, isPending: false, error: null } as never)
  const router = createMemoryRouter(
    [
      { path: '/teams/:teamId/stages/:stageId/correction', element: <CorrectionPage /> },
      { path: '/teams/:teamId', element: <p>Team page</p> },
    ],
    { initialEntries: ['/teams/7/stages/100/correction'] },
  )
  render(<RouterProvider router={router} />)
  return { send, withdraw }
}

describe('CorrectionPage', () => {
  it('starts from the result as it stands and sends the correction', async () => {
    const { send } = setup()
    expect(screen.getByText(/Alex Smith \(bib 30\), 0:42:15/)).toBeInTheDocument()
    expect(screen.getByLabelText('Who ran it')).toHaveValue('30')
    expect(screen.getByLabelText(/^Time/)).toHaveValue('0:42:15')

    await userEvent.selectOptions(screen.getByLabelText('Who ran it'), 'Sam Sample (bib 31)')
    await userEvent.clear(screen.getByLabelText(/^Time/))
    await userEvent.type(screen.getByLabelText(/^Time/), '0:44:02')
    await userEvent.type(screen.getByLabelText(/^Note/), 'We swapped legs')
    await userEvent.click(screen.getByRole('button', { name: 'Send correction' }))

    expect(send).toHaveBeenCalledWith({ bibNumber: 31, time: '00:44:02', didNotFinish: false, note: 'We swapped legs' }, expect.anything())
  })

  it('lists bibs with no runner too, and says when a time can’t be read', async () => {
    const { send } = setup()
    expect(screen.getByRole('option', { name: 'Bib 32 (no runner listed)' })).toBeInTheDocument()

    await userEvent.clear(screen.getByLabelText(/^Time/))
    await userEvent.type(screen.getByLabelText(/^Time/), '42 mins')
    await userEvent.click(screen.getByRole('button', { name: 'Send correction' }))

    expect(screen.getByText(/Enter the time as h:mm:ss/)).toBeInTheDocument()
    expect(send).not.toHaveBeenCalled()
  })

  it('sends no time for a runner who didn’t finish', async () => {
    const { send } = setup()
    await userEvent.click(screen.getByLabelText(/Didn’t finish/))
    expect(screen.getByLabelText(/^Time/)).toBeDisabled()
    await userEvent.click(screen.getByRole('button', { name: 'Send correction' }))
    expect(send).toHaveBeenCalledWith(expect.objectContaining({ time: null, didNotFinish: true }), expect.anything())
  })

  it('starts from a correction still waiting, which can be updated or withdrawn', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    const { withdraw } = setup([
      {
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
      },
    ])
    expect(screen.getByText(/Waiting for approval/)).toBeInTheDocument()
    expect(screen.getByLabelText('Who ran it')).toHaveValue('31')
    expect(screen.getByLabelText(/^Time/)).toHaveValue('0:44:02')
    expect(screen.getByLabelText(/^Note/)).toHaveValue('We swapped legs')
    expect(screen.getByRole('button', { name: 'Update correction' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Withdraw it' }))
    expect(withdraw).toHaveBeenCalled()
  })
})
