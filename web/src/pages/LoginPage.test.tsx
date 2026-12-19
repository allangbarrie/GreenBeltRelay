import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/client'
import { useLogin, useMe, useSendSignInCode, useVerifySignInCode } from '../api/queries'
import { LoginPage } from './LoginPage'

vi.mock('../api/queries', () => ({ useLogin: vi.fn(), useMe: vi.fn(), useSendSignInCode: vi.fn(), useVerifySignInCode: vi.fn() }))

const idle = { mutate: vi.fn(), reset: vi.fn(), isPending: false, isSuccess: false, isError: false, error: null }
type Callbacks = { onSuccess?: () => void; onError?: (e: unknown) => void }

let sendCode: ReturnType<typeof vi.fn>
let verify: ReturnType<typeof vi.fn>

beforeEach(() => {
  vi.mocked(useMe).mockReturnValue({ data: null } as never)
  sendCode = vi.fn()
  verify = vi.fn()
  vi.mocked(useSendSignInCode).mockReturnValue({ ...idle, mutate: sendCode } as never)
  vi.mocked(useVerifySignInCode).mockReturnValue({ ...idle, mutate: verify } as never)
})

function setup(loginAnswer: (cb: Callbacks) => void) {
  vi.mocked(useLogin).mockReturnValue({ ...idle, mutate: (_: unknown, cb: Callbacks) => loginAnswer(cb) } as never)
  const router = createMemoryRouter(
    [
      { path: '/login', element: <LoginPage /> },
      { path: '/admin', element: <p>Admin home</p> },
    ],
    { initialEntries: ['/login?returnTo=/admin'] },
  )
  render(<RouterProvider router={router} />)
  return router
}

async function signIn() {
  await userEvent.type(screen.getByLabelText('Email'), 'admin@example.com')
  await userEvent.type(screen.getByLabelText('Password'), 'Secret-Pass1')
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))
}

describe('LoginPage', () => {
  it('signs a captain straight in', async () => {
    const router = setup((cb) => cb.onSuccess?.())
    await signIn()
    expect(router.state.location.pathname).toBe('/admin')
    expect(sendCode).not.toHaveBeenCalled()
  })

  it('asks an administrator for the emailed code, then signs in', async () => {
    const router = setup((cb) => cb.onError?.(new ApiError(401, { detail: 'RequiresTwoFactor' })))
    await signIn()

    expect(screen.getByRole('heading', { name: 'Check your email' })).toBeInTheDocument()
    expect(screen.getByText('admin@example.com')).toBeInTheDocument()
    expect(sendCode).toHaveBeenCalledTimes(1) // sent straight away

    await userEvent.type(screen.getByLabelText('Code'), ' 123456 ')
    await userEvent.click(screen.getByLabelText(/Don't ask for a code on this device/))
    verify.mockImplementation((_: unknown, cb: Callbacks) => cb.onSuccess?.())
    await userEvent.click(screen.getByRole('button', { name: 'Sign in' }))

    expect(verify).toHaveBeenCalledWith({ code: '123456', trustDevice: true }, expect.anything())
    expect(router.state.location.pathname).toBe('/admin')
  })

  it('can send a new code', async () => {
    setup((cb) => cb.onError?.(new ApiError(401, { detail: 'RequiresTwoFactor' })))
    await signIn()
    await userEvent.click(screen.getByRole('button', { name: 'Send a new code' }))
    expect(sendCode).toHaveBeenCalledTimes(2)
  })

  it('explains a wrong code', async () => {
    vi.mocked(useVerifySignInCode).mockReturnValue({ ...idle, isError: true, error: new ApiError(401, { detail: 'InvalidCode' }) } as never)
    setup((cb) => cb.onError?.(new ApiError(401, { detail: 'RequiresTwoFactor' })))
    await signIn()
    expect(screen.getByRole('alert')).toHaveTextContent("That code isn't right or has expired")
  })

  it('explains the per-connection limit', async () => {
    const error = new ApiError(429, { title: 'Too many sign-in attempts' })
    vi.mocked(useLogin).mockReturnValue({ ...idle, isError: true, error, mutate: vi.fn() } as never)
    render(<RouterProvider router={createMemoryRouter([{ path: '/login', element: <LoginPage /> }], { initialEntries: ['/login'] })} />)
    expect(screen.getByRole('alert')).toHaveTextContent('Too many attempts from this connection')
  })
})
