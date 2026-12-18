import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError, unwrap } from './client'

// TanStack Query manages *server state*: it fetches, caches by key, de-duplicates identical requests,
// refetches when data may be stale and shares results between every component that asks for the same key.
// Components never call fetch themselves; they use these hooks.
//
// Keys are arrays, most general first, so related data can be refreshed together,
// e.g. invalidateQueries({ queryKey: ['teams'] }) refreshes every team list and team detail.
export const keys = {
  me: ['me'] as const,
  events: ['events'] as const,
  stages: (eventId: number) => ['events', eventId, 'stages'] as const,
  stageResults: (stageId: number) => ['stages', stageId, 'results'] as const,
  teams: (eventId: number) => ['teams', 'event', eventId] as const,
  team: (teamId: number) => ['teams', teamId] as const,
}

// ---- Public data ----

export function useEvents() {
  return useQuery({
    queryKey: keys.events,
    queryFn: () => unwrap(api.GET('/api/events')),
  })
}

/** The API lists events newest first, so the first one is this year's. */
export function useCurrentEvent() {
  const events = useEvents()
  return { ...events, data: events.data?.[0] }
}

export function useStages(eventId: number | undefined) {
  return useQuery({
    queryKey: keys.stages(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/stages', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined, // wait until we know which event
  })
}

export function useStageResults(stageId: number) {
  return useQuery({
    queryKey: keys.stageResults(stageId),
    queryFn: () => unwrap(api.GET('/api/stages/{stageId}/results', { params: { path: { stageId } } })),
    // Results change on race day: refresh every minute while the page is open. Phase 5 replaces this with live push.
    refetchInterval: 60_000,
  })
}

export function useTeams(eventId: number | undefined) {
  return useQuery({
    queryKey: keys.teams(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/teams', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

// ---- Signed-in data ----

export function useTeam(teamId: number) {
  return useQuery({
    queryKey: keys.team(teamId),
    queryFn: () => unwrap(api.GET('/api/teams/{teamId}', { params: { path: { teamId } } })),
  })
}

/**
 * The signed-in user, or null when signed out. A 401 here is normal (nobody is signed in),
 * so it becomes null rather than an error.
 */
export function useMe() {
  return useQuery({
    queryKey: keys.me,
    queryFn: async () => {
      try {
        return await unwrap(api.GET('/api/auth/me'))
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }
    },
    staleTime: 5 * 60_000,
  })
}

export function useLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    // useCookies=true: the API answers with an HttpOnly cookie instead of a token. JavaScript never sees
    // the credential, so a script injected into the page couldn't steal it.
    mutationFn: (credentials: { email: string; password: string }) =>
      unwrap(api.POST('/api/auth/login', { params: { query: { useCookies: true } }, body: credentials })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.me }),
  })
}

export function useLogout() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => unwrap(api.POST('/api/auth/logout')),
    // Forget everything cached while signed in (team details etc.), then mark the user as signed out.
    onSuccess: () => {
      queryClient.clear()
      queryClient.setQueryData(keys.me, null)
    },
  })
}
