import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError, type Schema } from '../api/client'
import { useCategories, useSaveRunner, useStages, useTeam } from '../api/queries'
import { RunnerFormPage } from './RunnerFormPage'

vi.mock('../api/queries', () => ({ useTeam: vi.fn(), useCategories: vi.fn(), useStages: vi.fn(), useSaveRunner: vi.fn() }))

const team: Schema<'TeamDetailDto'> = {
  id: 7,
  eventId: 1,
  name: 'Riverside Runners 1',
  teamCategoryId: 1,
  teamCategory: 'Open',
  bibs: [
    { id: 101, number: 1, runnerId: 900 }, // Alex's bib
    { id: 102, number: 2, runnerId: 901 }, // someone else's
    { id: 103, number: 3, runnerId: null }, // free
  ],
  runners: [
    {
      id: 900,
      firstName: 'Alex',
      lastName: 'Smith',
      categoryId: 1,
      category: 'Senior Men',
      bibId: 101,
      bibNumber: 1,
      earlyStartSaturdayStage: null,
      earlyStartSundayStage: 13,
    },
  ],
  warnings: [],
}

const stage = (id: number, number: number, name: string, day: 'Saturday' | 'Sunday'): Schema<'StageDto'> => ({
  id,
  number,
  name,
  day,
  cutoff: '01:30:00',
  isMountainStage: false,
})

const mutate = vi.fn()

function setup(path: string, saveError: unknown = null) {
  vi.mocked(useTeam).mockReturnValue({ data: team, isPending: false, isError: false } as never)
  vi.mocked(useCategories).mockReturnValue({
    data: [
      { id: 1, name: 'Senior Men', sex: 'Male' },
      { id: 2, name: 'Senior Women', sex: 'Female' },
    ],
    isPending: false,
    isError: false,
  } as never)
  vi.mocked(useStages).mockReturnValue({
    data: [
      stage(41, 1, 'Start', 'Saturday'),
      stage(42, 2, 'Lock Gate', 'Saturday'),
      stage(52, 12, 'Old Mill', 'Sunday'),
      stage(53, 13, 'Finish', 'Sunday'),
    ],
    isPending: false,
    isError: false,
  } as never)
  vi.mocked(useSaveRunner).mockReturnValue({ mutate, error: saveError, isPending: false } as never)

  const router = createMemoryRouter(
    [
      { path: '/teams/:teamId/runners/new', element: <RunnerFormPage /> },
      { path: '/teams/:teamId/runners/:runnerId', element: <RunnerFormPage /> },
    ],
    { initialEntries: [path] },
  )
  render(<RouterProvider router={router} />)
}

const optionLabels = (select: HTMLElement) => within(select).getAllByRole('option').map((o) => o.textContent)

describe('RunnerFormPage', () => {
  beforeEach(() => mutate.mockReset())

  it('offers only unassigned bibs when adding a runner', () => {
    setup('/teams/7/runners/new')
    expect(optionLabels(screen.getByLabelText('Bib'))).toEqual(['Not assigned yet', '3'])
  })

  it('keeps the runner’s own bib on offer when editing', () => {
    setup('/teams/7/runners/900')
    expect(screen.getByRole('heading', { name: 'Edit Alex Smith' })).toBeInTheDocument()
    expect(optionLabels(screen.getByLabelText('Bib'))).toEqual(['Not assigned yet', '1', '3'])
    expect(screen.getByLabelText('Saturday')).toHaveValue('')
    expect(screen.getByLabelText('Sunday')).toHaveValue('13')
  })

  it('offers each day’s own stages for an early start', () => {
    setup('/teams/7/runners/new')
    expect(optionLabels(screen.getByLabelText('Saturday'))).toEqual([
      'Normal start',
      'Starts early on stage 1: Start',
      'Starts early on stage 2: Lock Gate',
    ])
    expect(optionLabels(screen.getByLabelText('Sunday'))).toEqual([
      'Normal start',
      'Starts early on stage 12: Old Mill',
      'Starts early on stage 13: Finish',
    ])
  })

  it('sends the form as the API expects', async () => {
    setup('/teams/7/runners/new')
    const user = userEvent.setup()
    await user.type(screen.getByLabelText('First name'), '  Sam ')
    await user.type(screen.getByLabelText('Last name'), 'Jones')
    await user.selectOptions(screen.getByLabelText('Category'), 'Senior Women')
    await user.selectOptions(screen.getByLabelText('Bib'), '3')
    await user.selectOptions(screen.getByLabelText('Saturday'), 'Starts early on stage 2: Lock Gate')
    await user.click(screen.getByRole('button', { name: 'Add runner' }))

    expect(mutate).toHaveBeenCalledWith(
      {
        firstName: 'Sam',
        lastName: 'Jones',
        categoryId: 2,
        bibId: 103,
        earlyStartSaturdayStage: 2,
        earlyStartSundayStage: null,
      },
      expect.anything(),
    )
  })

  it('shows the API’s validation message on the right field', () => {
    setup(
      '/teams/7/runners/900',
      new ApiError(400, { errors: { BibId: ['That bib is already assigned to another runner.'] } }),
    )
    const bib = screen.getByLabelText('Bib')
    expect(bib).toHaveAttribute('aria-invalid', 'true')
    expect(bib).toHaveAccessibleDescription('That bib is already assigned to another runner.')
    expect(screen.getByRole('alert')).toHaveTextContent('Please correct the highlighted fields.')
  })
})
