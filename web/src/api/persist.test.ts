import { QueryClient } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'
import { isSaved } from './persist'

describe('isSaved', () => {
  it('saves only public results that loaded', async () => {
    const client = new QueryClient()
    await client.fetchQuery({ queryKey: ['leaderboard'], queryFn: () => 'rows', meta: { persist: true } })
    await client.fetchQuery({ queryKey: ['team', 3], queryFn: () => 'runners and emails' }) // signed-in data: never saved
    await client.fetchQuery({ queryKey: ['stage'], queryFn: () => Promise.reject(new Error('down')), meta: { persist: true }, retry: false }).catch(() => {})

    const saved = client.getQueryCache().getAll().filter(isSaved).map((q) => q.queryKey)
    expect(saved).toEqual([['leaderboard']])
  })
})
