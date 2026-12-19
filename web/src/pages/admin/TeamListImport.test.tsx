import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import { useImportTeamList, usePreviewTeamList } from '../../api/queries'
import { TeamListImport } from './TeamListImport'

vi.mock('../../api/queries', () => ({
  usePreviewTeamList: vi.fn(),
  useImportTeamList: vi.fn(),
}))

const row = (overrides: Partial<Schema<'TeamImportRowDto'>>): Schema<'TeamImportRowDto'> => ({
  line: 2,
  team: 'Hilltop Harriers',
  category: 'Open',
  captainEmail: 'hilltop@example.com',
  status: 'New',
  firstBib: 900,
  lastBib: 914,
  newCaptain: true,
  error: null,
  notes: ["Creates a captain account. Send the invite from Accounts when you're ready."],
  ...overrides,
})

const preview: Schema<'TeamImportPreviewDto'> = {
  rows: [
    row({}),
    row({ line: 3, team: 'Canal Path AC', status: 'Skipped', firstBib: null, lastBib: null, newCaptain: false, notes: ["Already in this event, so it's left as it is."] }),
    row({ line: 4, team: 'Ridge Rovers', category: 'Sprinters', status: 'Error', firstBib: null, lastBib: null, newCaptain: false, error: 'Unknown category "Sprinters".', notes: [] }),
  ],
  new: 1,
  skipped: 1,
  errors: 1,
  newCaptains: 1,
}

const previewMutate = vi.fn()
const importMutate = vi.fn()

function setup() {
  const idle = { isPending: false, error: null, reset: vi.fn() }
  previewMutate.mockImplementation((_text: string, options: { onSuccess: (p: typeof preview) => void }) => options.onSuccess(preview))
  importMutate.mockImplementation((_text: string, options: { onSuccess: (r: Schema<'TeamImportResultDto'>) => void }) =>
    options.onSuccess({ teamsAdded: 1, captainsCreated: 1, skipped: 1, errors: 1 }),
  )
  vi.mocked(usePreviewTeamList).mockReturnValue({ ...idle, mutate: previewMutate } as never)
  vi.mocked(useImportTeamList).mockReturnValue({ ...idle, mutate: importMutate } as never)

  const router = createMemoryRouter([{ path: '/', element: <TeamListImport eventId={1} /> }])
  render(<RouterProvider router={router} />)
}

describe('TeamListImport', () => {
  beforeEach(() => vi.clearAllMocks())

  it('checks a pasted list and shows what each row would do', async () => {
    setup()
    const user = userEvent.setup()
    await user.click(screen.getByText('Add teams from a list'))
    await user.type(screen.getByLabelText('Teams'), 'Hilltop Harriers,Open,hilltop@example.com')
    await user.click(screen.getByRole('button', { name: 'Check list' }))

    expect(previewMutate).toHaveBeenCalledWith('Hilltop Harriers,Open,hilltop@example.com', expect.anything())
    expect(screen.getByText(/1 new team \(1 new captain account\), 1 already added/)).toBeInTheDocument()
    const rows = screen.getAllByRole('row')
    expect(within(rows[1]).getByText('900–914')).toBeInTheDocument()
    expect(within(rows[2]).getByText('Already added')).toBeInTheDocument()
    expect(within(rows[3]).getByText('Unknown category "Sprinters".')).toBeInTheDocument()
  })

  it('adds the new teams and points to Accounts for the invites', async () => {
    setup()
    const user = userEvent.setup()
    await user.click(screen.getByText('Add teams from a list'))
    await user.type(screen.getByLabelText('Teams'), 'Hilltop Harriers,Open')
    await user.click(screen.getByRole('button', { name: 'Check list' }))
    await user.click(screen.getByRole('button', { name: 'Add 1 team' }))

    expect(importMutate).toHaveBeenCalledWith('Hilltop Harriers,Open', expect.anything())
    expect(screen.getByRole('status')).toHaveTextContent('Added 1 team and 1 captain account. No emails have been sent yet')
    expect(screen.getByRole('link', { name: 'Accounts' })).toHaveAttribute('href', '/admin/accounts')
    expect(screen.getByLabelText('Teams')).toHaveValue('')
  })

  it('reads an uploaded file into the box and checks it', async () => {
    setup()
    const user = userEvent.setup()
    await user.click(screen.getByText('Add teams from a list'))
    const file = new File(['Team,Category\nHilltop Harriers,Open\n'], 'teams.csv', { type: 'text/csv' })
    await user.upload(screen.getByLabelText('Upload CSV file'), file)

    expect(previewMutate).toHaveBeenCalledWith('Team,Category\nHilltop Harriers,Open\n', expect.anything())
    expect(screen.getByLabelText('Teams')).toHaveValue('Team,Category\nHilltop Harriers,Open\n')
  })
})
