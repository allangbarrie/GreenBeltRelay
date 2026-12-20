import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useCurrentEvent, useTeamResults } from '../api/queries'
import { setFavouriteTeam } from '../lib/favourite'
import { TeamResultsPage } from './TeamResultsPage'

vi.mock('../api/queries', () => ({ useCurrentEvent: vi.fn(), useTeamResults: vi.fn() }))

afterEach(() => setFavouriteTeam(null))

const stage = (overrides: Partial<Schema<'TeamStageDto'>>): Schema<'TeamStageDto'> => ({
  stageId: 100,
  stageNumber: 1,
  stageName: 'Start',
  hasResults: true,
  bibNumber: 31,
  runner: 'Alex Example',
  runnerCategory: 'V40',
  recordedTime: '01:00:00',
  countedTime: '01:00:00',
  cutoffApplied: false,
  earlyStart: false,
  noRunner: false,
  didNotFinish: false,
  stagePosition: 5,
  stageCategoryPosition: 2,
  stageEntries: 60,
  runningTotal: '01:00:00',
  position: 5,
  categoryPosition: 2,
  ...overrides,
})

const team: Schema<'TeamResultsDto'> = {
  teamId: 3,
  eventId: 1,
  team: 'Canal Path AC',
  teamCategory: 'Mixed',
  afterStage: 2,
  position: 3,
  categoryPosition: 1,
  teamCount: 60,
  total: '02:10:00',
  behindLeader: '00:04:30',
  behindCategoryLeader: '00:00:00',
  missingStages: [],
  stages: [
    stage({}),
    stage({
      stageId: 101,
      stageNumber: 2,
      stageName: 'Hill Top',
      runner: 'Sam Sample',
      recordedTime: '01:15:00',
      countedTime: '01:10:00',
      cutoffApplied: true,
      stagePosition: 12,
      runningTotal: '02:10:00',
      position: 3,
    }),
    stage({ stageId: 102, stageNumber: 3, stageName: 'Riverside', hasResults: false, runner: null, countedTime: null, position: null }),
  ],
}

function setup(data: Schema<'TeamResultsDto'> = team) {
  vi.mocked(useCurrentEvent).mockReturnValue({ data: undefined } as never)
  vi.mocked(useTeamResults).mockReturnValue({ data, isPending: false, isError: false } as never)
  const router = createMemoryRouter([{ path: '/teams/:teamId/results', element: <TeamResultsPage /> }], {
    initialEntries: ['/teams/3/results'],
  })
  render(<RouterProvider router={router} />)
}

describe('TeamResultsPage', () => {
  it('shows where the team stands and each stage run so far', () => {
    setup()

    expect(screen.getByRole('heading', { name: 'Canal Path AC' })).toBeInTheDocument()
    expect(screen.getByText('3rd')).toBeInTheDocument()
    expect(screen.getByText('of 60 teams')).toBeInTheDocument()
    expect(screen.getByText('+4:30 behind the leader')).toBeInTheDocument()

    const [, first, second] = screen.getAllByRole('row')
    expect(screen.getAllByRole('row')).toHaveLength(3) // stage 3 hasn't been run
    expect(within(first).getByText('Alex Example')).toBeInTheDocument()
    expect(within(second).getByText('Cutoff')).toBeInTheDocument()
    expect(within(second).getByText('12th of 60', { selector: 'td' })).toBeInTheDocument()
    expect(within(second).getByText('Up 2 from 5')).toBeInTheDocument()
    expect(within(second).getByRole('link', { name: /^2\s?results$/ })).toHaveAttribute('href', '/stages/101')
    expect(screen.getByText('Next: stage 3, Riverside.')).toBeInTheDocument()
  })

  it('follows and unfollows the team', async () => {
    setup()
    const button = screen.getByRole('button', { name: /Follow/ })
    expect(button).toHaveAttribute('aria-pressed', 'false')

    await userEvent.click(button)
    expect(button).toHaveAttribute('aria-pressed', 'true')
    expect(button).toHaveTextContent('Following')
    expect(JSON.parse(localStorage.getItem('gbr:favourite-team')!)).toEqual({ id: 3, name: 'Canal Path AC', eventId: 1 })

    await userEvent.click(button)
    expect(button).toHaveAttribute('aria-pressed', 'false')
  })

  it('explains why a team missing a stage isn’t placed', () => {
    setup({ ...team, position: null, categoryPosition: null, behindLeader: null, behindCategoryLeader: null, missingStages: [2] })
    expect(screen.getByText('Not placed yet')).toBeInTheDocument()
    expect(screen.getByText(/No time yet for stage 2/)).toBeInTheDocument()
  })

  it('says why a team is no longer eligible', () => {
    setup({ ...team, notEligible: 'No runner on stage 2' })
    expect(screen.getByText(/No longer eligible for the team results:/).closest('p')).toHaveTextContent('No runner on stage 2. The team can keep racing')
  })

  it('says when the race hasn’t started', () => {
    setup({ ...team, afterStage: null, position: null, stages: team.stages.map((s) => ({ ...s, hasResults: false })) })
    expect(screen.getByText(/hasn't started yet/)).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })
})

