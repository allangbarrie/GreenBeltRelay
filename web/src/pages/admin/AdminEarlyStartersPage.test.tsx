import { render, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import { useCurrentEvent, useEarlyStarters } from '../../api/queries'
import { AdminEarlyStartersPage } from './AdminEarlyStartersPage'

vi.mock('../../api/queries', () => ({ useCurrentEvent: vi.fn(), useEarlyStarters: vi.fn() }))

function setup(stages: Schema<'StageEarlyStartersDto'>[]) {
  vi.mocked(useCurrentEvent).mockReturnValue({
    data: { id: 1, name: 'Relay 2027', year: 2027, startDate: '2027-05-15' },
    isPending: false,
    isError: false,
  } as never)
  vi.mocked(useEarlyStarters).mockReturnValue({ data: stages, isPending: false, isError: false } as never)
  render(<AdminEarlyStartersPage />)
}

describe('AdminEarlyStartersPage', () => {
  it('lists each stage’s early starters by day', () => {
    setup([
      {
        stageId: 41,
        stageNumber: 1,
        stageName: 'Start',
        day: 'Saturday',
        starters: [
          { bibNumber: 4, runner: 'Jo Fell', team: 'Hilltop Harriers' },
          { bibNumber: 33, runner: 'Sam Brook', team: 'Canal Path AC' },
        ],
      },
      { stageId: 42, stageNumber: 2, stageName: 'Lock Gate', day: 'Saturday', starters: [] },
      {
        stageId: 52,
        stageNumber: 12,
        stageName: 'Old Mill',
        day: 'Sunday',
        starters: [{ bibNumber: null, runner: 'Ash Wood', team: 'Meadow Milers' }],
      },
    ])

    const stage1 = screen.getByRole('table', { name: 'Stage 1: Start (2)' })
    expect(within(stage1).getAllByRole('row').map((r) => r.textContent)).toEqual([
      'BibRunnerTeam',
      '4Jo FellHilltop Harriers',
      '33Sam BrookCanal Path AC',
    ])
    expect(screen.getByText('Stage 2: Lock Gate').parentElement).toHaveTextContent('Stage 2: Lock Gate none')
    expect(screen.getByRole('table', { name: 'Stage 12: Old Mill (1)' })).toHaveTextContent('—Ash WoodMeadow Milers')
  })

  it('says when nobody is starting early', () => {
    setup([{ stageId: 41, stageNumber: 1, stageName: 'Start', day: 'Saturday', starters: [] }])
    expect(screen.getByText('No early starters yet.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })
})
