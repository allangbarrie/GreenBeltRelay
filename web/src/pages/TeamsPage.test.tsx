import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useCurrentEvent, useMe, useRunnerIndex, useTeams } from '../api/queries'
import { setFavouriteTeam } from '../lib/favourite'
import { TeamsPage } from './TeamsPage'

vi.mock('../api/queries', () => ({ useCurrentEvent: vi.fn(), useMe: vi.fn(), useRunnerIndex: vi.fn(), useTeams: vi.fn() }))

afterEach(() => setFavouriteTeam(null))

const team = (id: number, name: string): Schema<'TeamSummaryDto'> => ({
  id,
  name,
  teamCategoryId: 1,
  teamCategory: 'Open',
  firstBib: id * 15,
  lastBib: id * 15 + 14,
  runnerCount: 11,
})

function setup() {
  vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1 }, isPending: false, isError: false } as never)
  vi.mocked(useMe).mockReturnValue({ data: null } as never)
  vi.mocked(useTeams).mockReturnValue({
    data: [team(1, 'Riverside Runners'), team(2, 'Hilltop Harriers'), team(3, 'Canal Path AC')],
    isPending: false,
    isError: false,
  } as never)
  vi.mocked(useRunnerIndex).mockReturnValue({
    data: [{ runner: 'Zoë Sample', teamId: 3, team: 'Canal Path AC', stages: [2] }],
  } as never)
  render(<RouterProvider router={createMemoryRouter([{ path: '/teams', element: <TeamsPage /> }], { initialEntries: ['/teams'] })} />)
}

const teamNames = () => screen.getAllByRole('row').slice(1).map((r) => within(r).getAllByRole('link')[0].textContent)

describe('TeamsPage', () => {
  it('links each team to its results page', () => {
    setup()
    expect(screen.getByRole('link', { name: 'Hilltop Harriers' })).toHaveAttribute('href', '/teams/2/results')
  })

  it('finds teams by team name or by a runner who has raced for them', async () => {
    setup()
    const search = screen.getByLabelText(/Find a team or runner/)

    await userEvent.type(search, 'hill')
    expect(teamNames()).toEqual(['Hilltop Harriers'])

    await userEvent.clear(search)
    await userEvent.type(search, 'zoe')
    expect(teamNames()).toEqual(['Canal Path AC'])
    expect(screen.getByText('Zoë Sample (stage 2)')).toBeInTheDocument()

    await userEvent.clear(search)
    await userEvent.type(search, 'nobody')
    expect(screen.getByText(/No team or runner matches/)).toBeInTheDocument()
  })

  it('puts the followed team first', () => {
    setFavouriteTeam({ id: 3, name: 'Canal Path AC', eventId: 1 })
    setup()
    expect(teamNames()).toEqual(['Canal Path AC', 'Riverside Runners', 'Hilltop Harriers'])
    expect(screen.getByText('Following')).toBeInTheDocument()
  })
})
