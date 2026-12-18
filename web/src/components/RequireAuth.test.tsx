import { render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider, useSearchParams } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useMe } from '../api/queries'
import { safeReturnTo } from '../lib/returnTo'
import { RequireAuth } from './RequireAuth'

// Replace the real useMe hook so the test controls who is "signed in" without a server.
vi.mock('../api/queries', () => ({ useMe: vi.fn() }))
const mockUseMe = vi.mocked(useMe)

function signedIn(user: object | null) {
  mockUseMe.mockReturnValue({ data: user, isPending: false, isError: false } as unknown as ReturnType<typeof useMe>)
}

/** Renders /my-teams behind RequireAuth, with a stand-in sign-in page that shows where it was sent. */
function renderProtectedPage() {
  const router = createMemoryRouter(
    [
      { element: <RequireAuth />, children: [{ path: '/my-teams', element: <p>Secret team page</p> }] },
      { path: '/login', element: <LoginLocation /> },
    ],
    { initialEntries: ['/my-teams'] },
  )
  render(<RouterProvider router={router} />)
}

function LoginLocation() {
  const [params] = useSearchParams()
  return <p>Sign-in page, returnTo={params.get('returnTo')}</p>
}

describe('RequireAuth', () => {
  beforeEach(() => mockUseMe.mockReset())

  it('sends signed-out visitors to the sign-in page', () => {
    signedIn(null)
    renderProtectedPage()
    expect(screen.getByText('Sign-in page, returnTo=/my-teams')).toBeInTheDocument()
    expect(screen.queryByText('Secret team page')).not.toBeInTheDocument()
  })

  it('shows the page to signed-in users', () => {
    signedIn({ id: '1', email: 'captain@example.com', roles: ['Captain'], teams: [] })
    renderProtectedPage()
    expect(screen.getByText('Secret team page')).toBeInTheDocument()
  })

  it('waits while checking who is signed in', () => {
    mockUseMe.mockReturnValue({ isPending: true } as unknown as ReturnType<typeof useMe>)
    renderProtectedPage()
    expect(screen.getByRole('status')).toHaveTextContent('Loading')
  })
})

describe('safeReturnTo', () => {
  it.each([
    ['/teams/3', '/teams/3'],
    [null, '/my-teams'],
    ['https://evil.example', '/my-teams'], // another site: refuse
    ['//evil.example', '/my-teams'], // protocol-relative URL to another site: refuse
  ])('%s -> %s', (input, expected) => {
    expect(safeReturnTo(input)).toBe(expected)
  })
})
