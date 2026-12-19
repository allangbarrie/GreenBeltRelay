import { useMemo, useSyncExternalStore } from 'react'

// The team a spectator follows is kept in the browser (localStorage), not on the server: spectators don't sign in,
// and nothing about it needs to leave their phone. It survives closing the page, and applies to this browser only.

export interface FavouriteTeam {
  id: number
  name: string
  /** Team ids belong to one year's event, so last year's favourite is ignored once a new event starts. */
  eventId: number
}

const KEY = 'gbr:favourite-team'
const listeners = new Set<() => void>()

function readRaw(): string | null {
  try {
    return localStorage.getItem(KEY)
  } catch {
    return null // storage blocked (some private-browsing modes): no favourite
  }
}

function parse(raw: string | null): FavouriteTeam | null {
  if (!raw) return null
  try {
    const value = JSON.parse(raw) as Partial<FavouriteTeam>
    return typeof value.id === 'number' && typeof value.name === 'string' && typeof value.eventId === 'number'
      ? { id: value.id, name: value.name, eventId: value.eventId }
      : null
  } catch {
    return null
  }
}

/** Follows a team, or stops following with null. Every component showing the favourite updates at once. */
export function setFavouriteTeam(team: FavouriteTeam | null) {
  try {
    if (team) localStorage.setItem(KEY, JSON.stringify(team))
    else localStorage.removeItem(KEY)
  } catch {
    // storage blocked: following just won't be remembered
  }
  listeners.forEach((listener) => listener())
}

// useSyncExternalStore lets React read a value that lives outside React. "storage" events also catch a change
// made in another tab of the same site.
function subscribe(listener: () => void) {
  listeners.add(listener)
  window.addEventListener('storage', listener)
  return () => {
    listeners.delete(listener)
    window.removeEventListener('storage', listener)
  }
}

/** The followed team, if any. Pass the current event's id to ignore a favourite from an earlier year. */
export function useFavouriteTeam(eventId?: number): FavouriteTeam | null {
  // The snapshot is the stored string, which stays the same object between renders until it changes.
  const raw = useSyncExternalStore(subscribe, readRaw, () => null)
  return useMemo(() => {
    const team = parse(raw)
    return team && (eventId === undefined || team.eventId === eventId) ? team : null
  }, [raw, eventId])
}
