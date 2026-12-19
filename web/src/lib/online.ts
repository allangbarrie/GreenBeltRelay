import { onlineManager, useQueryClient, type Query } from '@tanstack/react-query'
import { useSyncExternalStore } from 'react'

/**
 * TanStack Query assumes it's online at startup and only hears about changes after that. Opened from the home
 * screen with no signal, it would try every request and show errors, so tell it the real state first. While it
 * knows it's offline it pauses requests and the pages show the saved results.
 */
export function startOnlineTracking() {
  onlineManager.setOnline(navigator.onLine)
}

/** Whether the device has a connection. */
export function useOnline() {
  return useSyncExternalStore(
    (listener) => onlineManager.subscribe(listener),
    () => onlineManager.isOnline(),
    () => true,
  )
}

/** Saved results the open page is showing (still shown if the latest refresh failed). */
const shown = (query: Query) => query.meta?.persist === true && query.state.data !== undefined && query.getObserversCount() > 0

/**
 * When the results on screen were fetched: the oldest of those the open page shows, so the notice never makes
 * anything look newer than it is. Null if the page shows none.
 */
export function useShownResultsTime(): number | null {
  const cache = useQueryClient().getQueryCache()
  return useSyncExternalStore(
    (listener) => cache.subscribe(listener),
    () => {
      const times = cache.getAll().filter(shown).map((q) => q.state.dataUpdatedAt)
      return times.length > 0 ? Math.min(...times) : null
    },
  )
}

/**
 * The phone says it has signal but the results couldn't be refreshed: a weak signal, or the server is down.
 * The page carries on showing the saved results.
 */
export function useRefreshFailing(): boolean {
  const cache = useQueryClient().getQueryCache()
  return useSyncExternalStore(
    (listener) => cache.subscribe(listener),
    () => cache.getAll().some((q) => shown(q) && q.state.status === 'error'),
  )
}

/** The open page needs results that were never saved on this device (a page not opened before). */
export function useShownResultsMissing(): boolean {
  const cache = useQueryClient().getQueryCache()
  return useSyncExternalStore(
    (listener) => cache.subscribe(listener),
    () => cache.getAll().some((q) => q.meta?.persist === true && q.getObserversCount() > 0 && q.state.data === undefined),
  )
}
