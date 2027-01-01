import { cleanup, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useCurrentEvent, useLeaderboard, useMe, useStages } from '../api/queries'
import { setFavouriteTeam } from '../lib/favourite'
import { HomePage } from './HomePage'

vi.mock('../api/queries', () => ({ useCurrentEvent: vi.fn(), useLeaderboard: vi.fn(), useMe: vi.fn(), useStages: vi.fn() }))

const loaded = (data: unknown) => ({ data, isPending: false, isError: false }) as never

const allStages = Array.from({ length: 22 }, (_, i) => ({
  id: 100 + i + 1,
  number: i + 1,
  name: `Place ${i + 1}`,
  day: i < 11 ? 'Saturday' : 'Sunday',
  cutoff: '01:30:00',
  isMountainStage: i === 3,
})) as Schema<'StageDto'>[]

const row = (overrides: Partial<Schema<'LeaderboardRowDto'>>) => ({ teamId: 1, team: 'Riverside Runners', position: 1, total: '14:12:08', ...overrides })

/** The standings after a number of stages. */
const board = (after: number, rows = [row({}), row({ teamId: 2, team: 'Hilltop Harriers', position: 2, total: '14:20:00' })]) => ({
  afterStage: after || null,
  stagesWithResults: allStages.slice(0, after).map(({ number, name }) => ({ number, name })),
  rows: after ? rows : [],
})

function setup(standings: unknown = board(14), stages = allStages) {
  vi.mocked(useStages).mockReturnValue(loaded(stages))
  vi.mocked(useLeaderboard).mockReturnValue(standings === 'failed' ? ({ isPending: false, isError: true, error: new Error('No signal') } as never) : loaded(standings))
  render(<HomePage />, { wrapper: MemoryRouter })
}

beforeEach(() => {
  vi.mocked(useCurrentEvent).mockReturnValue(loaded({ id: 1, name: 'Relay 2027', year: 2027, startDate: '2027-05-15' }))
  vi.mocked(useMe).mockReturnValue(loaded(null))
})
afterEach(() => setFavouriteTeam(null))

const intro = () => document.querySelector('.home__intro')!
const stageLink = (name: RegExp) => screen.getByRole('link', { name })

describe('HomePage', () => {
  it('introduces the race and says who leads', () => {
    setup()
    expect(intro()).toHaveTextContent('22 stages around London, from Place 1 to Bushy Park, on Saturday 15 and Sunday 16 May.')
    expect(intro()).toHaveTextContent('Riverside Runners lead after stage 14 in 14:12:08.')
  })

  it('links each stage to its results, showing which are in and which is next', () => {
    setup()
    expect(stageLink(/^Stage 1 Place 1 Results in cutoff 1:30:00$/)).toHaveAttribute('href', '/stages/101')
    expect(stageLink(/^Stage 15 Place 15 Next up/)).toHaveClass('stage-row--next')
    expect(stageLink(/^Stage 16 Place 16/)).not.toHaveTextContent(/Results in|Next up/)
    expect(within(screen.getByRole('region', { name: 'Saturday' })).getAllByRole('link')).toHaveLength(11)
    expect(within(screen.getByRole('region', { name: 'Sunday' })).getAllByRole('link')).toHaveLength(11)
  })

  it('draws the stages with results on the map, and describes it', () => {
    setup()
    const map = screen.getByRole('img', { name: /^Map of the 22 stages.*Bushy Park\. 14 of 22 stages have results\. Stage 15, from Place 15, is next\./ })
    expect(map.querySelectorAll('.route__run')).toHaveLength(14)
  })

  it('ends stage 14 at Davy Down, filled in once its results are in', () => {
    setup()
    const davyDown = () => screen.getByText('Davy Down').closest('g')
    expect(davyDown()).toHaveClass('route__stage--done')
    expect(davyDown()).toHaveTextContent(/^EndDavy Down$/) // "End" in the circle, not a number
    expect(screen.getByRole('img', { name: /Stage 14 ends at Davy Down, and stage 15 starts on the other side/ })).toBeInTheDocument()
    cleanup()

    setup(board(13))
    expect(davyDown()).not.toHaveClass('route__stage--done')
  })

  it('names no leader and no next stage before the race', () => {
    setup(board(0))
    expect(intro()).not.toHaveTextContent('lead after')
    expect(screen.queryByText('Next up')).not.toBeInTheDocument()
    expect(screen.getByRole('img', { name: /No results yet/ })).toBeInTheDocument()
  })

  it('says who finished first once the last stage is in', () => {
    setup(board(22))
    expect(intro()).toHaveTextContent('Riverside Runners finished first in 14:12:08.')
    expect(screen.queryByText('Next up')).not.toBeInTheDocument()
  })

  it('names both teams when they are level', () => {
    setup(board(14, [row({}), row({ teamId: 2, team: 'Hilltop Harriers' })]))
    expect(intro()).toHaveTextContent('Riverside Runners and Hilltop Harriers are level in the lead after stage 14')
  })

  it('shows the followed team’s place and links to its race', () => {
    setFavouriteTeam({ id: 2, name: 'Hilltop Harriers', eventId: 1 })
    setup()
    expect(screen.getByRole('link', { name: 'Following Hilltop Harriers: 2nd, 14:20:00' })).toHaveAttribute('href', '/teams/2/results')
  })

  it('leaves the map out when the event does not have the usual 22 stages', () => {
    setup(board(2), allStages.slice(0, 20))
    expect(screen.queryByRole('img', { name: /^Map/ })).not.toBeInTheDocument()
    expect(stageLink(/^Stage 20/)).toBeInTheDocument()
  })

  it('still lists the stages when the standings can’t be loaded', () => {
    setup('failed')
    expect(stageLink(/^Stage 1 Place 1/)).toBeInTheDocument()
    expect(screen.queryByText('Results in')).not.toBeInTheDocument()
  })

  it('marks mountain stages for organisers only', () => {
    setup()
    expect(screen.queryByText('Mountain')).not.toBeInTheDocument()
    vi.mocked(useMe).mockReturnValue(loaded({ roles: ['Administrator'] }))
    setup()
    expect(screen.getAllByText('Mountain')).toHaveLength(1)
  })
})
