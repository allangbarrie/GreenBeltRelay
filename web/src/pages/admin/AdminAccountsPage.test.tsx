import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Schema } from '../../api/client'
import { useCreateUser, useDeleteUser, useMe, useSendInvites, useSetPassword, useSetRole, useUsers } from '../../api/queries'
import { AdminAccountsPage } from './AdminAccountsPage'

vi.mock('../../api/queries', () => ({
  useUsers: vi.fn(),
  useMe: vi.fn(),
  useSetRole: vi.fn(),
  useDeleteUser: vi.fn(),
  useSendInvites: vi.fn(),
  useCreateUser: vi.fn(),
  useSetPassword: vi.fn(),
}))

const user = (overrides: Partial<Schema<'UserDto'>>): Schema<'UserDto'> => ({
  id: 'u1',
  email: 'admin@example.com',
  roles: ['Administrator'],
  teams: [],
  lockedOut: false,
  hasPassword: true,
  invitedAt: null,
  ...overrides,
})

const users = [
  user({}),
  user({ id: 'u2', email: 'new@example.com', roles: ['Captain'], hasPassword: false }),
  user({ id: 'u3', email: 'invited@example.com', roles: ['Captain'], hasPassword: false, invitedAt: '2026-12-19T10:00:00Z' }),
]

const sendMutate = vi.fn()

function setup(sendData: Schema<'SendInvitesDto'> | undefined = undefined) {
  const idle = { mutate: vi.fn(), isPending: false, error: null, reset: vi.fn() }
  vi.mocked(useUsers).mockReturnValue({ data: users, isPending: false, isError: false } as never)
  vi.mocked(useMe).mockReturnValue({ data: { id: 'u1' } } as never)
  vi.mocked(useSetRole).mockReturnValue(idle as never)
  vi.mocked(useDeleteUser).mockReturnValue(idle as never)
  vi.mocked(useCreateUser).mockReturnValue(idle as never)
  vi.mocked(useSetPassword).mockReturnValue(idle as never)
  vi.mocked(useSendInvites).mockReturnValue({ ...idle, mutate: sendMutate, data: sendData } as never)
  render(<AdminAccountsPage />)
}

describe('AdminAccountsPage invites', () => {
  beforeEach(() => vi.clearAllMocks())

  it('shows who can sign in and who still needs an invite', () => {
    setup()
    const rows = screen.getAllByRole('row')
    expect(within(rows[1]).getByText('Active')).toBeInTheDocument()
    expect(within(rows[1]).queryByRole('button', { name: /invite/ })).not.toBeInTheDocument()
    expect(within(rows[2]).getByText('Invite not sent')).toBeInTheDocument()
    expect(within(rows[3]).getByText('Invited 19 Dec')).toBeInTheDocument()
    expect(within(rows[3]).getByRole('button', { name: /^Resend invite ?to invited@example.com$/ })).toBeInTheDocument()
  })

  it('sends one invite, or all that are not yet sent after confirming', async () => {
    setup()
    const clicker = userEvent.setup()
    await clicker.click(screen.getByRole('button', { name: /^Send invite ?to new@example.com$/ }))
    expect(sendMutate).toHaveBeenLastCalledWith(['u2'])

    vi.spyOn(window, 'confirm').mockReturnValue(true)
    await clicker.click(screen.getByRole('button', { name: 'Send invites (1)' }))
    expect(window.confirm).toHaveBeenCalledWith('Email 1 captain a link to choose their password?')
    expect(sendMutate).toHaveBeenLastCalledWith(undefined)
  })

  it('warns when email is not set up on the server', () => {
    setup({ sent: 0, alreadyActive: 0, emailWorking: false })
    expect(screen.getByRole('alert')).toHaveTextContent("Email isn't set up on the server")
  })
})
