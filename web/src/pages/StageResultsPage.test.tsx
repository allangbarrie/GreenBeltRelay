import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../api/client'
import { useStageResults } from '../api/queries'
import { StageResultsPage } from './StageResultsPage'

// No event loaded: the page explains the default penalties (1, 2 and 3 seconds).
vi.mock('../api/queries', () => ({ useStageResults: vi.fn(), useCurrentEvent: () => ({ data: undefined }) }))

type Row = Schema<'StageResultRowDto'>

const row = (overrides: Partial<Row>): Row => ({
  position: 1,
  teamId: 1,
  bibNumber: 1,
  runner: 'Runner',
  team: 'Team',
  category: 'Senior Men',
  categoryPosition: 1,
  recordedTime: '01:00:00',
  countedTime: '01:00:00',
  cutoffApplied: false,
  earlyStart: false,
  noRunner: false,
  didNotFinish: false,
  behindLeader: '00:00:00',
  behindCategoryLeader: '00:00:00',
  ...overrides,
})

const results: Schema<'StageResultsDto'> = {
  stageId: 1,
  stageNumber: 2,
  stageName: 'Staines',
  rows: [
    row({ position: 1, teamId: 1, bibNumber: 16, runner: 'Ash Hughes', category: 'V35 Men', categoryPosition: 1 }),
    row({
      position: 2,
      teamId: 2,
      bibNumber: 61,
      runner: 'Morgan Wright',
      category: 'V35 Women',
      categoryPosition: 1,
      countedTime: '01:02:37',
      behindLeader: '00:02:37',
    }),
    row({
      position: 3,
      teamId: 3,
      bibNumber: 91,
      runner: 'Jordan Hall',
      category: 'V35 Men',
      categoryPosition: 2,
      countedTime: '01:04:10',
      behindLeader: '00:04:10',
      behindCategoryLeader: '00:04:10',
    }),
    row({
      position: 4,
      teamId: 4,
      bibNumber: null,
      runner: 'No runner',
      team: 'Canal Path AC',
      category: null,
      categoryPosition: null,
      recordedTime: '01:45:00',
      countedTime: '01:45:03',
      noRunner: true,
      behindLeader: '00:45:03',
      behindCategoryLeader: null,
    }),
  ],
}

function renderPage() {
  vi.mocked(useStageResults).mockReturnValue({
    data: results,
    isPending: false,
    isError: false,
  } as unknown as ReturnType<typeof useStageResults>)
  const router = createMemoryRouter([{ path: '/stages/:stageId', element: <StageResultsPage /> }], {
    initialEntries: ['/stages/1'],
  })
  render(<RouterProvider router={router} />)
}

/**
 * The cells of the table row containing the given runner, keyed by column heading: the wide-screen text, without
 * the second line that only phones show (jsdom applies no media queries, so it's in every cell's text).
 */
function cellsFor(runner: string) {
  const headings = screen.getAllByRole('columnheader').map((h) => h.textContent)
  const cells = within(screen.getByRole('row', { name: new RegExp(runner) })).getAllByRole('cell')
  return Object.fromEntries(cells.map((cell, i) => [headings[i], wideText(cell)]))
}

function wideText(cell: HTMLElement) {
  const copy = cell.cloneNode(true) as HTMLElement
  copy.querySelectorAll('.cell-sub').forEach((sub) => sub.remove())
  return copy.textContent
}

/** The phone-only second lines in the given runner's row. */
function phoneLinesFor(runner: string) {
  const row = screen.getByRole('row', { name: new RegExp(runner) })
  return [...row.querySelectorAll('.cell-sub')].map((sub) => sub.textContent)
}

describe('StageResultsPage', () => {
  it('shows overall and category placings side by side', () => {
    renderPage()
    expect(cellsFor('Jordan Hall')).toMatchObject({
      'Pos.': '3',
      Time: '1:04:10',
      Behind: '+4:10',
      Category: 'V35 Men',
      'Cat. pos.': '2',
      'Cat. behind': '+4:10',
    })
    // A category winner placed second overall: no category gap, but an overall one.
    expect(cellsFor('Morgan Wright')).toMatchObject({ 'Pos.': '2', Behind: '+2:37', 'Cat. pos.': '1', 'Cat. behind': '' })
  })

  it('shows the time behind the category leader when one category is chosen', async () => {
    renderPage()
    const user = userEvent.setup()
    await user.selectOptions(screen.getByLabelText('Category'), 'V35 Women')

    // Second overall, but leading the category: no gap, on wide screens or phones.
    const cells = cellsFor('Morgan Wright')
    expect(cells).toMatchObject({ 'Pos.': '2', Behind: '', 'Cat. pos.': '1', Bib: '61' })
    expect(cells).not.toHaveProperty('Cat. behind')
    expect(phoneLinesFor('Morgan Wright')).toEqual(['Team · 1st V35 Women', ''])
    expect(screen.getByTitle('Time behind the V35 Women leader')).toHaveTextContent('Behind')

    await user.selectOptions(screen.getByLabelText('Category'), 'V35 Men')
    expect(cellsFor('Jordan Hall')).toMatchObject({ Behind: '+4:10' })

    await user.selectOptions(screen.getByLabelText('Category'), 'All runners')
    expect(cellsFor('Morgan Wright')).toMatchObject({ Behind: '+2:37', 'Cat. behind': '' })
  })

  it('on phones, puts the team and category place under the runner, and the gap under the time', () => {
    renderPage()
    expect(phoneLinesFor('Jordan Hall')).toEqual(['Team · 2nd V35 Men', '+4:10'])
    expect(phoneLinesFor('Canal Path AC')).toEqual(['Canal Path AC', '+45:03'])
  })

  it('shows a team with no runner at the cutoff + 3s, without a bib or category', () => {
    renderPage()
    const cells = cellsFor('Canal Path AC')
    expect(cells).toMatchObject({ 'Pos.': '4', Category: '—', 'Cat. pos.': '—', Bib: '—' })
    expect(cells.Time).toBe('1:45:03No runner')
  })

  it('marks a runner who didn’t finish, counted at the cutoff + 2s', () => {
    vi.mocked(useStageResults).mockReturnValue({
      data: { ...results, rows: [row({ runner: 'Sam Wood', didNotFinish: true, countedTime: '01:45:02' })] },
      isPending: false,
      isError: false,
    } as unknown as ReturnType<typeof useStageResults>)
    render(
      <RouterProvider router={createMemoryRouter([{ path: '/stages/:stageId', element: <StageResultsPage /> }], { initialEntries: ['/stages/1'] })} />,
    )
    expect(cellsFor('Sam Wood').Time).toBe('1:45:02DNF')
  })

  it('shows the time a runner ran over the cutoff on hover, or that no time was taken', () => {
    vi.mocked(useStageResults).mockReturnValue({
      data: {
        ...results,
        rows: [
          row({ teamId: 1, runner: 'Sam Wood', recordedTime: '01:52:10', countedTime: '01:45:00', cutoffApplied: true }),
          row({ teamId: 2, runner: 'Ali Brook', recordedTime: null, countedTime: '01:45:00', cutoffApplied: true }),
          row({ teamId: 3, runner: 'Jo Fell', recordedTime: null, countedTime: '01:45:01', earlyStart: true }),
        ],
      },
      isPending: false,
      isError: false,
    } as unknown as ReturnType<typeof useStageResults>)
    render(
      <RouterProvider router={createMemoryRouter([{ path: '/stages/:stageId', element: <StageResultsPage /> }], { initialEntries: ['/stages/1'] })} />,
    )
    const badge = (runner: string, label: string) =>
      within(screen.getByRole('row', { name: new RegExp(runner) })).getByText(label)
    expect(badge('Sam Wood', 'Cutoff')).toHaveAttribute('title', 'Ran 1:52:10: counts as the cutoff')
    expect(badge('Ali Brook', 'Cutoff')).toHaveAttribute('title', 'No time taken: counts as the cutoff')
    expect(badge('Jo Fell', 'Early start')).toHaveAttribute('title', 'Started early: counts as the cutoff + 1 second')
  })

  it('filtering by category keeps each runner’s overall position', async () => {
    renderPage()
    await userEvent.selectOptions(screen.getByLabelText('Category'), 'V35 Men')

    expect(screen.queryByText('Morgan Wright')).not.toBeInTheDocument()
    expect(cellsFor('Jordan Hall')).toMatchObject({ 'Pos.': '3', 'Cat. pos.': '2' })
    expect(screen.getByText('2 runners')).toBeInTheDocument()
  })
})
