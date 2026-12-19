import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import { useUsage } from '../../api/queries'
import { AdminUsagePage } from './AdminUsagePage'

vi.mock('../../api/queries', () => ({ useUsage: vi.fn() }))

function setup(data: Schema<'UsageDto'>) {
  vi.mocked(useUsage).mockReturnValue({ data, isPending: false, isError: false } as never)
  render(<AdminUsagePage />)
}

describe('AdminUsagePage', () => {
  it('shows who is watching now and the latest day’s counts', () => {
    setup({
      watchingNow: 12,
      days: [
        {
          date: '2027-05-16',
          visitors: 140,
          pageViews: 610,
          peakWatching: 45,
          pages: [
            { path: '/', label: 'Results (home page)', views: 400 },
            { path: '/stages/3', label: 'Stage 3: Riverside (2027)', views: 210 },
          ],
        },
        { date: '2027-05-15', visitors: 90, pageViews: 300, peakWatching: 20, pages: [] },
      ],
    })

    // Each tile is a term and its values; "Visitors" etc. are also table headings, so look only at the terms.
    const stat = (name: string) =>
      screen
        .getAllByRole('term')
        .find((term) => term.textContent === name)!
        .closest('div')!
    expect(within(stat('Watching now')).getByText('12')).toBeInTheDocument()
    expect(within(stat('Visitors')).getByText('140')).toBeInTheDocument()
    expect(within(stat('Page views')).getByText('610')).toBeInTheDocument()
    expect(within(stat('Most watching at once')).getByText('45')).toBeInTheDocument()

    const rows = within(screen.getByRole('table')).getAllByRole('row')
    expect(rows).toHaveLength(3) // header + 2 days, newest first
    expect(rows[1]).toHaveTextContent('16 May 2027')
    expect(rows[2]).toHaveTextContent('15 May 2027')
  })

  it('lists each day’s pages when opened', async () => {
    setup({
      watchingNow: 0,
      days: [
        {
          date: '2027-05-16',
          visitors: 2,
          pageViews: 3,
          peakWatching: 1,
          pages: [
            { path: '/', label: 'Results (home page)', views: 2 },
            { path: '/leaderboard', label: 'Leaderboard', views: 1 },
          ],
        },
      ],
    })

    await userEvent.setup().click(screen.getByText('2 pages'))
    expect(screen.getByText('Leaderboard').closest('li')).toHaveTextContent('Leaderboard 1')
  })

  it('says when no one has visited yet', () => {
    setup({ watchingNow: 0, days: [] })
    expect(screen.getByText('No spectators yet.')).toBeInTheDocument()
    expect(screen.queryByText('Visitors')).not.toBeInTheDocument()
  })
})
