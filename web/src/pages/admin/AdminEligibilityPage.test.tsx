import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import { useCurrentEvent, useDecideEligibility, useEligibility, useTeams } from '../../api/queries'
import { AdminEligibilityPage } from './AdminEligibilityPage'

vi.mock('../../api/queries', () => ({
  useCurrentEvent: vi.fn(),
  useEligibility: vi.fn(),
  useDecideEligibility: vi.fn(),
  useTeams: vi.fn(),
}))

const base: Schema<'TeamEligibilityDto'> = {
  teamId: 7,
  team: 'Canal Path AC',
  category: 'Mixed',
  out: null,
  toDecide: ['Sam Sample (bib 31) ran stage 14 without running a Saturday stage'],
  decision: 'None',
  note: null,
  notEligible: null,
}
const dnf: Schema<'TeamEligibilityDto'> = {
  ...base,
  teamId: 8,
  team: 'Hilltop Harriers',
  toDecide: [],
  out: 'Alex Smith (bib 45) didn’t finish stage 3',
  notEligible: 'Alex Smith (bib 45) didn’t finish stage 3',
}

function setup(teams: Schema<'TeamEligibilityDto'>[]) {
  const mutate = vi.fn()
  vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1, name: 'Green Belt Relay 2027' }, isPending: false, isError: false } as never)
  vi.mocked(useEligibility).mockReturnValue({ data: teams, isPending: false, isError: false } as never)
  vi.mocked(useDecideEligibility).mockReturnValue({ mutate, isPending: false, error: null, variables: undefined } as never)
  vi.mocked(useTeams).mockReturnValue({
    data: [
      { id: 7, name: 'Canal Path AC' },
      { id: 9, name: 'Riverside Runners' },
    ],
  } as never)
  render(<RouterProvider router={createMemoryRouter([{ path: '/', element: <AdminEligibilityPage /> }])} />)
  return mutate
}

describe('AdminEligibilityPage', () => {
  it('lists a substitution to decide on, and allows it', async () => {
    const mutate = setup([base])
    expect(screen.getByText('Sam Sample (bib 31) ran stage 14 without running a Saturday stage')).toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Reason for Canal Path AC'), 'Injured on stage 4')
    await userEvent.click(screen.getByRole('button', { name: /^Allow \(injury\) ?Canal/ }))
    expect(mutate).toHaveBeenCalledWith({ teamId: 7, decision: 'Allowed', note: 'Injured on stage 4' })
  })

  it('needs a reason to rule a team not eligible', async () => {
    const mutate = setup([base])
    const notEligible = screen.getByRole('button', { name: /^Not eligible ?Canal/ })
    await userEvent.click(notEligible)
    expect(mutate).not.toHaveBeenCalled()
    expect(screen.getByText(/Give the reason/)).toBeInTheDocument()

    await userEvent.type(screen.getByLabelText('Reason for Canal Path AC'), 'Not an injury')
    await userEvent.click(notEligible)
    expect(mutate).toHaveBeenCalledWith({ teamId: 7, decision: 'NotEligible', note: 'Not an injury' })
  })

  it('shows teams out because of a result, and decisions that can be taken back', async () => {
    const mutate = setup([dnf, { ...base, decision: 'Allowed', note: 'Injured on stage 4' }])
    expect(screen.getByText(/didn’t finish stage 3\. To change this, correct the result\./)).toBeInTheDocument()
    expect(screen.getByText('No substitutions waiting.')).toBeInTheDocument()
    expect(screen.getByText('Allowed: Injured on stage 4')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: /^Take back ?the decision on Canal/ }))
    expect(mutate).toHaveBeenCalledWith({ teamId: 7, decision: 'None', note: undefined })
  })

  it('asks for no decision on a team a result already rules out', async () => {
    const substitution = 'Sam Sample (bib 31) ran stage 14 without running a Saturday stage'
    setup([{ ...base, out: 'Alex Smith (bib 45) didn’t finish stage 3', notEligible: 'Alex Smith (bib 45) didn’t finish stage 3' }])
    expect(screen.getByText('No substitutions waiting.')).toBeInTheDocument()
    expect(screen.getByText(substitution)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /Canal Path AC/ })).not.toBeInTheDocument()
    expect(screen.queryByLabelText('Reason for Canal Path AC')).not.toBeInTheDocument()
    expect(within(screen.getByLabelText('Team')).queryByRole('option', { name: 'Canal Path AC' })).not.toBeInTheDocument()
  })

  it('still lets a decision made on such a team be taken back', async () => {
    const mutate = setup([{ ...base, out: 'Alex Smith (bib 45) didn’t finish stage 3', decision: 'NotEligible', note: 'DNF', notEligible: 'DNF' }])
    await userEvent.click(screen.getByRole('button', { name: /^Take back ?the decision on Canal/ }))
    expect(mutate).toHaveBeenCalledWith({ teamId: 7, decision: 'None', note: undefined })
  })

  it('rules out another team for a reason the results don’t show', async () => {
    const mutate = setup([{ ...base, decision: 'NotEligible', note: 'Not an injury', notEligible: 'Not an injury' }])
    const select = screen.getByLabelText('Team')
    // A team already ruled out isn't offered again.
    expect(within(select).queryByRole('option', { name: 'Canal Path AC' })).not.toBeInTheDocument()
    await userEvent.selectOptions(select, 'Riverside Runners')
    await userEvent.type(screen.getByLabelText('Reason'), 'Broke the race rules')
    await userEvent.click(screen.getByRole('button', { name: 'Not eligible' }))
    expect(mutate).toHaveBeenCalledWith({ teamId: 9, decision: 'NotEligible', note: 'Broke the race rules' }, expect.anything())
  })
})
