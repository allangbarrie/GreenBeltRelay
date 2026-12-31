import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useCurrentEvent, useLeaderboard } from '../api/queries'
import { setFavouriteTeam } from '../lib/favourite'
import { LeaderboardPage } from './LeaderboardPage'

vi.mock('../api/queries', () => ({ useCurrentEvent: vi.fn(), useLeaderboard: vi.fn() }))

afterEach(() => setFavouriteTeam(null))

const row = (overrides: Partial<Schema<'LeaderboardRowDto'>>): Schema<'LeaderboardRowDto'> => ({
  position: 1,
  previousPosition: 1,
  teamId: 1,
  team: 'Team',
  teamCategory: 'Mixed',
  categoryPosition: 1,
  total: '05:00:00',
  behindLeader: '00:00:00',
  behindCategoryLeader: '00:00:00',
  missingStages: [],
  ...overrides,
})

const board: Schema<'LeaderboardDto'> = {
  afterStage: 3,
  stagesWithResults: [
    { number: 1, name: 'Start' },
    { number: 2, name: 'Middle' },
    { number: 3, name: 'Hill Top' },
  ],
  rows: [
    row({ teamId: 1, team: 'Riverside Runners', position: 1, previousPosition: 2 }),
    row({ teamId: 2, team: 'Hilltop Harriers', position: 2, previousPosition: 1, total: '05:03:10', behindLeader: '00:03:10' }),
    row({ teamId: 3, team: 'Canal Path AC', position: null, previousPosition: null, total: '03:20:00', missingStages: [3] }),
  ],
}

function setup(path = '/leaderboard') {
  vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1, name: 'Relay 2027', year: 2027, startDate: '2027-05-15' }, isPending: false, isError: false } as never)
  vi.mocked(useLeaderboard).mockReturnValue({ data: board, isPending: false, isError: false, isPlaceholderData: false } as never)
  const router = createMemoryRouter([{ path: '/leaderboard', element: <LeaderboardPage /> }], { initialEntries: [path] })
  render(<RouterProvider router={router} />)
  return router
}

describe('LeaderboardPage', () => {
  it('shows who moved up and down, and lists teams still missing a stage unplaced', () => {
    setup()
    const [, first, second, third] = screen.getAllByRole('row')

    expect(within(first).getByText('Up 1 from 2')).toBeInTheDocument()
    expect(within(second).getByText('Down 1 from 1')).toBeInTheDocument()
    expect(within(third).getByText('—', { selector: 'td.num:first-child' })).toBeInTheDocument()
    expect(within(third).getByText('No time for stage 3')).toBeInTheDocument()
    expect(within(second).getByText('+3:10', { selector: 'td' })).toBeInTheDocument()
  })

  it('greys out a team no longer eligible but keeps its place', () => {
    vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1, name: 'Relay 2027', year: 2027, startDate: '2027-05-15' }, isPending: false, isError: false } as never)
    vi.mocked(useLeaderboard).mockReturnValue({
      data: { ...board, rows: [board.rows[0], { ...board.rows[1], notEligible: 'Sam Jones (bib 17) didn’t finish stage 2' }, board.rows[2]] },
      isPending: false,
      isError: false,
      isPlaceholderData: false,
    } as never)
    render(<RouterProvider router={createMemoryRouter([{ path: '/leaderboard', element: <LeaderboardPage /> }], { initialEntries: ['/leaderboard'] })} />)

    const out = screen.getByRole('link', { name: /Hilltop Harriers ?\(no longer eligible\)/ })
    expect(out).toHaveClass('team--out')
    expect(out).toHaveAttribute('title', 'No longer eligible for the team results: Sam Jones (bib 17) didn’t finish stage 2')
    expect(within(out.closest('tr')!).getByText('2', { selector: 'td.num:first-child' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Riverside Runners' })).not.toHaveClass('team--out')
  })

  it('shows the time behind the category leader when one category is chosen', async () => {
    vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1, name: 'Relay 2027', year: 2027, startDate: '2027-05-15' }, isPending: false, isError: false } as never)
    vi.mocked(useLeaderboard).mockReturnValue({
      data: {
        ...board,
        rows: [
          row({ teamId: 1, team: 'Riverside Runners', teamCategory: 'Open' }),
          row({ teamId: 2, team: 'Hilltop Harriers', position: 2, behindLeader: '00:03:10' }),
          row({ teamId: 3, team: 'Canal Path AC', position: 3, categoryPosition: 2, behindLeader: '00:05:00', behindCategoryLeader: '00:01:50' }),
        ],
      },
      isPending: false,
      isError: false,
      isPlaceholderData: false,
    } as never)
    render(<RouterProvider router={createMemoryRouter([{ path: '/leaderboard', element: <LeaderboardPage /> }], { initialEntries: ['/leaderboard'] })} />)
    const rowOf = (team: string) => screen.getByRole('link', { name: team }).closest('tr')!

    // All teams: behind the race leader, with the category gap in its own column.
    expect(rowOf('Canal Path AC')).toHaveTextContent('+5:00')
    expect(rowOf('Canal Path AC')).toHaveTextContent('+1:50')

    const user = userEvent.setup()
    await user.selectOptions(screen.getByLabelText('Category'), 'Mixed')
    expect(rowOf('Hilltop Harriers')).not.toHaveTextContent('+') // leads the category
    expect(rowOf('Canal Path AC')).toHaveTextContent('+1:50')
    expect(rowOf('Canal Path AC')).not.toHaveTextContent('+5:00')
    expect(screen.getByTitle('Time behind the Mixed leader')).toHaveTextContent('Behind')
    expect(screen.queryByText('Cat. behind')).not.toBeInTheDocument()

    await user.selectOptions(screen.getByLabelText('Category'), 'All teams')
    expect(rowOf('Canal Path AC')).toHaveTextContent('+5:00')
  })

  it('puts an earlier stage in the address so the view can be shared', async () => {
    const router = setup()
    await userEvent.setup().selectOptions(screen.getByLabelText('After stage'), '2')

    expect(router.state.location.search).toBe('?after=2')
    expect(useLeaderboard).toHaveBeenLastCalledWith(1, 2)
  })

  it('highlights the followed team, links every team to its page and offers a jump to it', () => {
    setFavouriteTeam({ id: 2, name: 'Hilltop Harriers', eventId: 1 })
    setup()
    const [, first, second] = screen.getAllByRole('row')

    expect(second).toHaveClass('row--favourite')
    expect(first).not.toHaveClass('row--favourite')
    expect(within(second).getByText('Following')).toBeInTheDocument()
    expect(within(first).getByRole('link', { name: 'Riverside Runners' })).toHaveAttribute('href', '/teams/1/results')
    expect(screen.getByRole('link', { name: /Jump to Hilltop Harriers/ })).toHaveAttribute('href', '#team-2')
  })
})
