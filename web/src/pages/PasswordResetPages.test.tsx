import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/client'
import { useForgotPassword, useResetPassword } from '../api/queries'
import { ForgotPasswordPage, ResetPasswordPage } from './PasswordResetPages'

vi.mock('../api/queries', () => ({ useForgotPassword: vi.fn(), useResetPassword: vi.fn() }))

const idle = { mutate: vi.fn(), isPending: false, isSuccess: false, isError: false, error: null }

function renderAt(path: string) {
  const router = createMemoryRouter(
    [
      { path: '/forgot-password', element: <ForgotPasswordPage /> },
      { path: '/reset-password', element: <ResetPasswordPage /> },
    ],
    { initialEntries: [path] },
  )
  render(<RouterProvider router={router} />)
}

describe('ForgotPasswordPage', () => {
  it('asks for the reset email', async () => {
    const mutate = vi.fn()
    vi.mocked(useForgotPassword).mockReturnValue({ ...idle, mutate } as never)
    renderAt('/forgot-password')

    await userEvent.type(screen.getByLabelText('Email'), ' sam@example.com ')
    await userEvent.click(screen.getByRole('button', { name: 'Send the link' }))

    expect(mutate).toHaveBeenCalledWith('sam@example.com')
  })

  it('says the same thing whether or not the address has an account', () => {
    vi.mocked(useForgotPassword).mockReturnValue({ ...idle, isSuccess: true } as never)
    renderAt('/forgot-password')
    expect(screen.getByRole('status')).toHaveTextContent(/has an account, an email with a link/)
  })
})

describe('ResetPasswordPage', () => {
  it('sends the email and code from the link with the new password', async () => {
    const mutate = vi.fn()
    vi.mocked(useResetPassword).mockReturnValue({ ...idle, mutate } as never)
    renderAt('/reset-password?email=sam%40example.com&code=abc_123')

    await userEvent.type(screen.getByLabelText('New password'), 'Fresh-Passw0rd')
    await userEvent.type(screen.getByLabelText('New password again'), 'Fresh-Passw0rd')
    await userEvent.click(screen.getByRole('button', { name: 'Save new password' }))

    expect(mutate).toHaveBeenCalledWith({ email: 'sam@example.com', resetCode: 'abc_123', newPassword: 'Fresh-Passw0rd' })
  })

  it('won’t save when the two passwords differ', async () => {
    vi.mocked(useResetPassword).mockReturnValue(idle as never)
    renderAt('/reset-password?email=sam%40example.com&code=abc_123')

    await userEvent.type(screen.getByLabelText('New password'), 'Fresh-Passw0rd')
    await userEvent.type(screen.getByLabelText('New password again'), 'Fresh-Passw0rd!')

    expect(screen.getByText("The two passwords don't match.")).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save new password' })).toBeDisabled()
  })

  it('explains an expired or used link', () => {
    const error = new ApiError(400, { errors: { InvalidToken: ['Invalid token.'] } })
    vi.mocked(useResetPassword).mockReturnValue({ ...idle, isError: true, error } as never)
    renderAt('/reset-password?email=sam%40example.com&code=old')

    expect(screen.getByRole('alert')).toHaveTextContent('This link has expired or has already been used.')
  })

  it('handles a link with parts missing', () => {
    vi.mocked(useResetPassword).mockReturnValue(idle as never)
    renderAt('/reset-password?email=sam%40example.com')
    expect(screen.getByText(/This link isn't complete/)).toBeInTheDocument()
  })
})
