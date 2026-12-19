import { onlineManager, QueryClient, QueryClientProvider, useQuery } from '@tanstack/react-query'
import { act, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { OfflineNotice } from './OfflineNotice'

afterEach(() => onlineManager.setOnline(true))

/** A page showing one saved result that was fetched at the given time. */
function Page() {
  useQuery({ queryKey: ['results'], queryFn: () => 'x', meta: { persist: true }, enabled: false })
  return <OfflineNotice />
}

function setup(savedAt?: number) {
  const client = new QueryClient()
  if (savedAt) client.setQueryData(['results'], 'saved', { updatedAt: savedAt })
  render(
    <QueryClientProvider client={client}>
      <Page />
    </QueryClientProvider>,
  )
}

describe('OfflineNotice', () => {
  it('shows nothing while online', () => {
    setup(Date.now())
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('says how old the results on screen are when the connection drops', () => {
    // Saturday 15 May 2027, 14:32 local time.
    setup(new Date(2027, 4, 15, 14, 32).getTime())
    act(() => onlineManager.setOnline(false))
    expect(screen.getByRole('status')).toHaveTextContent("You're offline. Showing results saved at Sat 14:32.")
  })

  it('explains when the page has nothing saved', () => {
    setup()
    act(() => onlineManager.setOnline(false))
    expect(screen.getByRole('status')).toHaveTextContent("This page hasn't been opened on this device before")
  })

  it('says when results can’t be refreshed even though the phone has signal', async () => {
    const client = new QueryClient()
    // Saved on Friday 2 January 2026 at 09:05, so it's stale and the page tries to refresh it.
    client.setQueryData(['results'], 'saved', { updatedAt: new Date(2026, 0, 2, 9, 5).getTime() })
    function Failing() {
      useQuery({ queryKey: ['results'], queryFn: () => Promise.reject(new Error('no signal')), meta: { persist: true }, retry: false, staleTime: 0 })
      return <OfflineNotice />
    }
    render(
      <QueryClientProvider client={client}>
        <Failing />
      </QueryClientProvider>,
    )
    expect(await screen.findByRole('status')).toHaveTextContent("Can't reach the results right now. Showing results saved at Fri 09:05.")
  })
})
