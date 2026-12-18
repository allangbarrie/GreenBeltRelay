import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import {
  useAddNoRunner,
  useCurrentEvent,
  useMissingResults,
  usePreviewCsv,
  usePreviewSheet,
  useResultsSheet,
  useSaveResults,
  useStages,
} from '../../api/queries'
import { AdminResultsPage } from './AdminResultsPage'

vi.mock('../../api/queries', () => ({
  useCurrentEvent: vi.fn(),
  useStages: vi.fn(),
  useResultsSheet: vi.fn(),
  usePreviewCsv: vi.fn(),
  usePreviewSheet: vi.fn(),
  useSaveResults: vi.fn(),
  useMissingResults: vi.fn(),
  useAddNoRunner: vi.fn(),
}))

const row = (overrides: Partial<Schema<'ImportRowDto'>>): Schema<'ImportRowDto'> => ({
  line: 2,
  stage: '1',
  bib: '5',
  time: '1:00:00',
  stageNumber: 1,
  bibNumber: 5,
  recordedTime: '01:00:00',
  team: 'Riverside Runners 1',
  runner: 'Alex Smith',
  status: 'New',
  currentTime: null,
  error: null,
  notes: [],
  didNotFinish: false,
  currentDidNotFinish: false,
  ...overrides,
})

const preview: Schema<'ImportPreviewDto'> = {
  rows: [
    row({ line: 2 }),
    row({ line: 3, bibNumber: 6, bib: '6', status: 'Update', recordedTime: '01:10:00', currentTime: '01:12:00' }),
    row({ line: 4, bibNumber: 7, bib: '7', status: 'Unchanged' }),
    row({ line: 5, bib: '999', bibNumber: 999, status: 'Error', error: "Bib 999 isn't issued to any team.", team: null, runner: null }),
  ],
  new: 1,
  updates: 1,
  unchanged: 1,
  errors: 1,
  missing: [{ stageId: 21, stageNumber: 1, stageName: 'Start', teams: ['Canal Path AC', 'Hilltop Harriers'] }],
}

const saveMutate = vi.fn()

function setup({ sheetUrl = null as string | null } = {}) {
  const idle = { mutate: vi.fn(), isPending: false, error: null, reset: vi.fn() }
  vi.mocked(useCurrentEvent).mockReturnValue({ data: { id: 1, name: 'Relay 2027', year: 2027, startDate: '2027-05-15' }, isPending: false, isError: false } as never)
  vi.mocked(useStages).mockReturnValue({ data: [], isPending: false, isError: false } as never)
  vi.mocked(useResultsSheet).mockReturnValue({ data: { url: sheetUrl, serviceAccountEmail: null } } as never)
  // The preview "request" answers straight away with the sample preview.
  vi.mocked(usePreviewCsv).mockReturnValue({
    ...idle,
    mutate: (_text: string, options: { onSuccess: (p: typeof preview) => void }) => options.onSuccess(preview),
  } as never)
  vi.mocked(usePreviewSheet).mockReturnValue(idle as never)
  vi.mocked(useSaveResults).mockReturnValue({ ...idle, mutate: saveMutate } as never)
  vi.mocked(useMissingResults).mockReturnValue({ data: [], isPending: false, isError: false } as never)
  vi.mocked(useAddNoRunner).mockReturnValue(idle as never)

  const router = createMemoryRouter([{ path: '/admin/results', element: <AdminResultsPage /> }], { initialEntries: ['/admin/results'] })
  render(<RouterProvider router={router} />)
}

describe('AdminResultsPage', () => {
  beforeEach(() => saveMutate.mockReset())

  it('previews an uploaded CSV, hiding unchanged rows until asked', async () => {
    setup()
    const user = userEvent.setup()
    await user.upload(screen.getByLabelText('Upload CSV file'), new File(['1,5,1:00:00'], 'results.csv', { type: 'text/csv' }))

    expect(screen.getByText(/1 new, 1 to update, 1 unchanged/)).toBeInTheDocument()
    const table = screen.getByRole('table')
    expect(within(table).getAllByRole('row')).toHaveLength(1 + 3) // header + new, update, problem
    expect(within(table).getByText("Bib 999 isn't issued to any team.")).toBeInTheDocument()
    expect(within(table).getByText('was 1:12:00')).toBeInTheDocument()

    await user.click(screen.getByLabelText('Show unchanged rows'))
    expect(within(table).getAllByRole('row')).toHaveLength(1 + 4)
  })

  it('lists teams that would still have no result on the stages in the file', async () => {
    setup()
    await userEvent.setup().upload(screen.getByLabelText('Upload CSV file'), new File(['x'], 'results.csv'))

    const missing = screen.getByRole('heading', { name: 'Still missing after this import' }).parentElement!
    expect(within(missing).getByText(/Canal Path AC, Hilltop Harriers/)).toBeInTheDocument()
    expect(within(missing).getByRole('link', { name: 'Stage 1, Start' })).toHaveAttribute('href', '/admin/results/21')
  })

  it('saves only new and changed rows', async () => {
    setup()
    const user = userEvent.setup()
    await user.upload(screen.getByLabelText('Upload CSV file'), new File(['x'], 'results.csv'))
    await user.click(screen.getByRole('button', { name: 'Save 2 results' }))

    expect(saveMutate).toHaveBeenCalledWith(
      [
        { stageNumber: 1, bibNumber: 5, time: '01:00:00', didNotFinish: false },
        { stageNumber: 1, bibNumber: 6, time: '01:10:00', didNotFinish: false },
      ],
      expect.anything(),
    )
  })

  it('offers sheet import only once the event has a sheet', () => {
    setup()
    expect(screen.queryByRole('button', { name: 'Import from Google Sheet' })).not.toBeInTheDocument()
  })

  it('shows the sheet import button when the event has a sheet link', () => {
    setup({ sheetUrl: 'https://docs.google.com/spreadsheets/d/abc/edit' })
    expect(screen.getByRole('button', { name: 'Import from Google Sheet' })).toBeInTheDocument()
  })
})
