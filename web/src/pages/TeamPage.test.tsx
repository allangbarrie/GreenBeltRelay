import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useDeleteRunner, useMe, useTakeSpareBib, useTeam, useTeamCorrections, useTeamResults } from '../api/queries'
import { TeamPage } from './TeamPage'

vi.mock('../api/queries', () => ({
  useTeam: vi.fn(),
  useDeleteRunner: vi.fn(),
  useTeamResults: vi.fn(),
  useTeamCorrections: vi.fn(),
  useMe: vi.fn(),
  useTakeSpareBib: vi.fn(),
}))

const stage = (overrides: Partial<Schema<'TeamStageDto'>>): Schema<'TeamStageDto'> => ({
  stageId: 100,
  stageNumber: 1,
  stageName: 'Start',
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
  runningTotal: '00:42:15',
  position: 5,
  categoryPosition: 2,
  ...overrides,
})

const correction = (overrides: Partial<Schema<'CorrectionDto'>>): Schema<'CorrectionDto'> => ({
  id: 1,
  stageId: 100,
  stageNumber: 1,
  stageName: 'Start',
  teamId: 7,
  team: 'Canal Path AC',
  status: 'Pending',
  current: { bibNumber: 30, runner: 'Alex Smith', time: '00:42:15', didNotFinish: false },
  proposed: { bibNumber: 30, runner: 'Alex Smith', time: '00:41:15', didNotFinish: false },
  note: null,
  requestedBy: 'captain@example.com',
  requestedAt: '2027-05-15T10:00:00Z',
  reviewedBy: null,
  reviewedAt: null,
  reviewNote: null,
  ...overrides,
})

function setup(warnings: string[], corrections: Schema<'CorrectionDto'>[] = [], roles = ['Captain']) {
  const takeBib = vi.fn()
  const team: Schema<'TeamDetailDto'> = {
    id: 7,
    eventId: 1,
    name: 'Canal Path AC',
    teamCategoryId: 2,
    teamCategory: 'Women',
    bibs: [{ id: 101, number: 30, runnerId: 900 }],
    runners: [
      {
        id: 900,
        firstName: 'Alex',
        lastName: 'Smith',
        categoryId: 1,
        category: 'Senior Men',
        bibId: 101,
        bibNumber: 30,
        earlyStartSaturdayStage: 4,
        earlyStartSundayStage: null,
      },
    ],
    warnings,
  }
  vi.mocked(useTeam).mockReturnValue({ data: team, isPending: false, isError: false } as never)
  const stages = [stage({}), stage({ stageId: 101, stageNumber: 2, stageName: 'Hill', bibNumber: 31, runner: 'Sam Sample', recordedTime: null }), stage({ stageId: 102, stageNumber: 3, hasResults: false, bibNumber: null, runner: null })]
  vi.mocked(useTeamResults).mockReturnValue({ data: { stages }, isPending: false, isError: false } as never)
  vi.mocked(useTeamCorrections).mockReturnValue({ data: corrections, isPending: false, isError: false } as never)
  vi.mocked(useDeleteRunner).mockReturnValue({ mutate: vi.fn(), isPending: false, error: null } as never)
  vi.mocked(useMe).mockReturnValue({ data: { email: 'someone@example.com', roles } } as never)
  vi.mocked(useTakeSpareBib).mockReturnValue({ mutate: takeBib, isPending: false, error: null } as never)
  const router = createMemoryRouter([{ path: '/teams/:teamId', element: <TeamPage /> }], { initialEntries: ['/teams/7'] })
  render(<RouterProvider router={router} />)
  return takeBib
}

describe('TeamPage', () => {
  it('notes where the runners don’t fit the team category', () => {
    setup(['Women teams are women only: Alex Smith (Senior Men) is not.'])
    expect(screen.getByText('Women teams are women only: Alex Smith (Senior Men) is not.')).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'Stage 4' })).toBeInTheDocument() // the early start stage
  })

  it('shows no note when everything fits', () => {
    setup([])
    expect(screen.queryByText(/teams are|teams need/)).not.toBeInTheDocument()
  })

  it('lists the stages run so far, each with a link to correct it', () => {
    setup([])
    const correct = screen.getAllByRole('link', { name: /^Correct ?stage/ })
    expect(correct.map((l) => l.getAttribute('href'))).toEqual(['/teams/7/stages/100/correction', '/teams/7/stages/101/correction'])
    expect(screen.getByRole('cell', { name: 'Alex Smith (30)' })).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'No time' })).toBeInTheDocument()
  })

  it('marks a stage with a correction waiting, and says what became of the ones checked', () => {
    setup([], [
      correction({}),
      correction({ id: 2, stageId: 101, stageNumber: 2, status: 'Rejected', reviewNote: 'The finish clock says 45:10', proposed: { bibNumber: 31, runner: 'Sam Sample', time: '00:40:00', didNotFinish: false } }),
      correction({ id: 3, stageId: 101, stageNumber: 2, status: 'Approved' }),
    ])
    expect(screen.getByText('Correction waiting')).toBeInTheDocument()
    expect(screen.getByText(/Stage 2: Sam Sample \(31\), 0:40:00/).closest('li')).toHaveTextContent('Not approved: The finish clock says 45:10')
    expect(screen.getByText('Approved')).toBeInTheDocument()
  })

  it('lets an administrator move a spare number here from another team', async () => {
    const takeBib = setup([], [], ['Administrator'])
    await userEvent.type(screen.getByLabelText('Add a spare number from another team'), '89')
    await userEvent.click(screen.getByRole('button', { name: 'Move it here' }))
    expect(takeBib).toHaveBeenCalledWith(89, expect.anything())
  })

  it('doesn’t offer captains a spare number from another team', () => {
    setup([])
    expect(screen.queryByLabelText('Add a spare number from another team')).not.toBeInTheDocument()
  })
})
