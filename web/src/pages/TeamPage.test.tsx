import { render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useDeleteRunner, useTeam } from '../api/queries'
import { TeamPage } from './TeamPage'

vi.mock('../api/queries', () => ({ useTeam: vi.fn(), useDeleteRunner: vi.fn() }))

function setup(warnings: string[]) {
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
  vi.mocked(useDeleteRunner).mockReturnValue({ mutate: vi.fn(), isPending: false, error: null } as never)
  const router = createMemoryRouter([{ path: '/teams/:teamId', element: <TeamPage /> }], { initialEntries: ['/teams/7'] })
  render(<RouterProvider router={router} />)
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
})
