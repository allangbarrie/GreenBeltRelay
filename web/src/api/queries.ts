import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api, ApiError, unwrap, type Schema } from './client'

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
  stage: (stageId: number) => ['stages', stageId] as const,
  stageResults: (stageId: number) => ['stages', stageId, 'results'] as const,
  resultsSheet: (eventId: number) => ['events', eventId, 'results-sheet'] as const,
  // Everything worked out from an event's results sits under ['events', id, 'standings'], so a results change
  // can refresh all of it with one prefix.
  standings: (eventId: number) => ['events', eventId, 'standings'] as const,
  leaderboard: (eventId: number, afterStage?: number) => ['events', eventId, 'standings', 'leaderboard', afterStage ?? 'latest'] as const,
  mountains: (eventId: number) => ['events', eventId, 'standings', 'mountains'] as const,
  runnerIndex: (eventId: number) => ['events', eventId, 'standings', 'runners'] as const,
  // Not under an event (the page only knows the team), so live updates refresh every team's with this prefix.
  teamResults: (teamId: number) => ['team-results', teamId] as const,
  recordBreakers: (eventId: number) => ['events', eventId, 'standings', 'record-breakers'] as const,
  missingResults: (eventId: number) => ['events', eventId, 'standings', 'missing-results'] as const,
  // Worked out from the results, so it's under standings: a results change refreshes it.
  eligibility: (eventId: number) => ['events', eventId, 'standings', 'eligibility'] as const,
  records: ['records'] as const,
  teams: (eventId: number) => ['teams', 'event', eventId] as const,
  team: (teamId: number) => ['teams', teamId] as const,
  // Under 'teams' so saving a runner refreshes it.
  earlyStarters: (eventId: number) => ['teams', 'early-starters', eventId] as const,
  categories: ['categories'] as const,
  teamCategories: ['team-categories'] as const,
  users: ['users'] as const,
  usage: ['usage'] as const,
  // Captains' corrections: everything under 'corrections', so sending, approving or rejecting refreshes every list.
  teamCorrections: (teamId: number) => ['corrections', 'team', teamId] as const,
  eventCorrections: (eventId: number, status: CorrectionStatus) => ['corrections', 'event', eventId, status] as const,
}

export type CorrectionStatus = Schema<'CorrectionStatus'>

// ---- Public data ----

export function useEvents() {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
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
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.stages(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/stages', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined, // wait until we know which event
  })
}

export function useStage(stageId: number | undefined) {
  return useQuery({
    queryKey: keys.stage(stageId ?? 0),
    queryFn: () => unwrap(api.GET('/api/stages/{stageId}', { params: { path: { stageId: stageId! } } })),
    enabled: stageId !== undefined, // a new stage has nothing to load
  })
}

export function useStageResults(stageId: number) {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.stageResults(stageId),
    queryFn: () => unwrap(api.GET('/api/stages/{stageId}/results', { params: { path: { stageId } } })),
    // No polling: the live connection (api/live.ts) says when this stage's results change.
  })
}

/** Team standings after a stage; the latest stage with results when afterStage is undefined. */
export function useLeaderboard(eventId: number | undefined, afterStage?: number) {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.leaderboard(eventId ?? 0, afterStage),
    queryFn: () =>
      unwrap(
        api.GET('/api/events/{eventId}/leaderboard', {
          params: { path: { eventId: eventId! }, query: afterStage === undefined ? {} : { afterStage } },
        }),
      ),
    enabled: eventId !== undefined,
    // While a new stage is loading, keep showing the previous one rather than flashing "Loading…".
    placeholderData: (previous) => previous,
  })
}

export function useMountains(eventId: number | undefined) {
  return useQuery({
    // Organisers only, so not saved for offline (only public results are; see api/persist.ts).
    queryKey: keys.mountains(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/mountains', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

export function useRecords() {
  return useQuery({
    // Organisers only, so not saved for offline (only public results are; see api/persist.ts).
    queryKey: keys.records,
    queryFn: () => unwrap(api.GET('/api/records')),
  })
}

export function useTeams(eventId: number | undefined) {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.teams(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/teams', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

/** One team's race so far, for the public "follow a team" page. */
export function useTeamResults(teamId: number | undefined) {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.teamResults(teamId ?? 0),
    queryFn: () => unwrap(api.GET('/api/teams/{teamId}/results', { params: { path: { teamId: teamId! } } })),
    enabled: teamId !== undefined,
  })
}

/** Runners who have raced, with their teams, for searching by a runner's name. */
export function useRunnerIndex(eventId: number | undefined) {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.runnerIndex(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/runners', { params: { path: { eventId: eventId! } } })),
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

/** Administrators' second step: email a sign-in code (again) to whoever just gave the right password. */
export function useSendSignInCode() {
  return useMutation({
    mutationFn: () => unwrap(api.POST('/api/auth/two-factor/send-code')),
  })
}

/** Checks the emailed code and finishes signing in, with a cookie like useLogin. */
export function useVerifySignInCode() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: { code: string; trustDevice: boolean }) =>
      unwrap(api.POST('/api/auth/two-factor/verify', { params: { query: { useCookies: true } }, body })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.me }),
  })
}

/**
 * Asks for a password-reset email. The API answers 200 whether or not the address has an account, so this can't be
 * used to find out who has one.
 */
export function useForgotPassword() {
  return useMutation({
    mutationFn: (email: string) => unwrap(api.POST('/api/auth/forgotPassword', { body: { email } })),
  })
}

/** Sets a new password with the code from the emailed link. */
export function useResetPassword() {
  return useMutation({
    mutationFn: (body: Schema<'ResetPasswordRequest'>) => unwrap(api.POST('/api/auth/resetPassword', { body })),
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

// ---- Lookup lists (rarely change, so cache them for the session) ----

export function useCategories() {
  return useQuery({
    meta: { persist: true }, // public results: saved for offline (api/persist.ts)
    queryKey: keys.categories,
    queryFn: () => unwrap(api.GET('/api/categories')),
    staleTime: Infinity,
  })
}

export function useTeamCategories() {
  return useQuery({
    queryKey: keys.teamCategories,
    queryFn: () => unwrap(api.GET('/api/team-categories')),
    staleTime: Infinity,
  })
}

// ---- Changing data ----
//
// A mutation sends a change to the API. Afterwards it *invalidates* the cached queries that the change
// makes out of date; any page showing them refetches in the background. ['teams'] matches every team
// list and every team detail, because keys are matched by prefix.

/** Refresh everything that shows teams or runners: team lists and details, results (runner names) and /me. */
function useInvalidateTeams() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['teams'] }),
      queryClient.invalidateQueries({ queryKey: ['stages'] }),
      queryClient.invalidateQueries({ queryKey: keys.me }),
      queryClient.invalidateQueries({ queryKey: keys.users }),
    ])
}

export function useUpdateTeam(teamId: number) {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: (body: Schema<'UpdateTeamRequest'>) =>
      unwrap(api.PUT('/api/teams/{teamId}', { params: { path: { teamId } }, body })),
    onSuccess: invalidate,
  })
}

export function useSaveRunner(teamId: number, runnerId?: number) {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: (body: Schema<'RunnerRequest'>) =>
      runnerId === undefined
        ? unwrap(api.POST('/api/teams/{teamId}/runners', { params: { path: { teamId } }, body }))
        : unwrap(api.PUT('/api/runners/{runnerId}', { params: { path: { runnerId } }, body })),
    onSuccess: invalidate,
  })
}

export function useDeleteRunner() {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: (runnerId: number) => unwrap(api.DELETE('/api/runners/{runnerId}', { params: { path: { runnerId } } })),
    onSuccess: invalidate,
  })
}

// ---- Administrators ----

/**
 * Moves a spare bib from another team to this one, by number (a club lending one team a spare from another).
 * Refreshes every team, since two change.
 */
export function useTakeSpareBib(teamId: number) {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: (number: number) => unwrap(api.POST('/api/teams/{teamId}/bibs', { params: { path: { teamId } }, body: { number } })),
    onSuccess: invalidate,
  })
}

export function useCreateTeam(eventId: number) {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: (body: Schema<'CreateTeamRequest'>) =>
      unwrap(api.POST('/api/events/{eventId}/teams', { params: { path: { eventId } }, body })),
    onSuccess: invalidate,
  })
}

export function useDeleteTeam() {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: (teamId: number) => unwrap(api.DELETE('/api/teams/{teamId}', { params: { path: { teamId } } })),
    onSuccess: invalidate,
  })
}

export function useSetCaptain() {
  const invalidate = useInvalidateTeams()
  return useMutation({
    mutationFn: ({ teamId, userId }: { teamId: number; userId: string | null }) =>
      unwrap(api.PUT('/api/teams/{teamId}/captain', { params: { path: { teamId } }, body: { userId } })),
    onSuccess: invalidate,
  })
}

/** Checks a CSV list of teams and captains. Saves nothing, so there's nothing to refresh. */
export function usePreviewTeamList(eventId: number) {
  return useMutation({
    mutationFn: (text: string) =>
      unwrap(api.POST('/api/events/{eventId}/teams/import/preview', { params: { path: { eventId } }, body: { text } })),
  })
}

/** Adds the new teams in a list, creating captains' accounts (without sending anything). */
export function useImportTeamList(eventId: number) {
  const invalidate = useInvalidateTeams() // also refreshes the accounts list
  return useMutation({
    mutationFn: (text: string) =>
      unwrap(api.POST('/api/events/{eventId}/teams/import', { params: { path: { eventId } }, body: { text } })),
    onSuccess: invalidate,
  })
}

/** Spectator numbers. Refreshed every 15 seconds while the page is open, so "watching now" stays current. */
export function useUsage() {
  return useQuery({
    queryKey: keys.usage,
    queryFn: () => unwrap(api.GET('/api/usage')),
    refetchInterval: 15_000,
  })
}

export function useUsers() {
  return useQuery({
    queryKey: keys.users,
    queryFn: () => unwrap(api.GET('/api/users')),
  })
}

function useInvalidateUsers() {
  const queryClient = useQueryClient()
  return () => queryClient.invalidateQueries({ queryKey: keys.users })
}

export function useCreateUser() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: (body: Schema<'CreateUserRequest'>) => unwrap(api.POST('/api/users', { body })),
    onSuccess: invalidate,
  })
}

export function useSetRole() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: ({ userId, role }: { userId: string; role: string }) =>
      unwrap(api.PUT('/api/users/{userId}/role', { params: { path: { userId } }, body: { role } })),
    onSuccess: invalidate,
  })
}

export function useSetPassword() {
  const invalidate = useInvalidateUsers() // the account now has a password
  return useMutation({
    mutationFn: ({ userId, newPassword }: { userId: string; newPassword: string }) =>
      unwrap(api.PUT('/api/users/{userId}/password', { params: { path: { userId } }, body: { newPassword } })),
    onSuccess: invalidate,
  })
}

/** Emails "choose your password" links: to the accounts given, or (no ids) every captain not yet invited. */
export function useSendInvites() {
  const invalidate = useInvalidateUsers()
  return useMutation({
    mutationFn: (userIds?: string[]) => unwrap(api.POST('/api/users/invites', { body: { userIds: userIds ?? null } })),
    onSuccess: invalidate,
  })
}

export function useDeleteUser() {
  const invalidate = useInvalidateTeams() // their teams lose a captain
  return useMutation({
    mutationFn: (userId: string) => unwrap(api.DELETE('/api/users/{userId}', { params: { path: { userId } } })),
    onSuccess: invalidate,
  })
}

// ---- Events and stages (administrators) ----
//
// Every key under ['events'] (event list, each event's stages and results sheet) and ['stages'] (single stages
// and their results) is refreshed after these changes. Coarse, but these screens are used rarely, by one person.

function useInvalidateEvents() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: keys.events }),
      queryClient.invalidateQueries({ queryKey: ['stages'] }),
    ])
}

/** Resolves to the new event, whose id the caller needs to copy stages into it. */
export function useCreateEvent() {
  const invalidate = useInvalidateEvents()
  return useMutation({
    mutationFn: (body: Schema<'EventRequest'>) => unwrap(api.POST('/api/events', { body })),
    onSuccess: invalidate,
  })
}

export function useUpdateEvent(eventId: number) {
  const invalidate = useInvalidateEvents()
  return useMutation({
    mutationFn: (body: Schema<'EventRequest'>) =>
      unwrap(api.PUT('/api/events/{eventId}', { params: { path: { eventId } }, body })),
    onSuccess: invalidate,
  })
}

/** Changing penalties changes every counted time, so everything results-related is refreshed. */
export function useSetPenalties(eventId: number) {
  const invalidate = useInvalidateResults()
  return useMutation({
    mutationFn: (body: Schema<'PenaltiesRequest'>) =>
      unwrap(api.PUT('/api/events/{eventId}/penalties', { params: { path: { eventId } }, body })),
    onSuccess: invalidate,
  })
}

export function useDeleteEvent() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (eventId: number) => unwrap(api.DELETE('/api/events/{eventId}', { params: { path: { eventId } } })),
    // Teams, results and everything else belonged to the event: start afresh.
    onSuccess: () => queryClient.invalidateQueries(),
  })
}

export function useCopyStages() {
  const invalidate = useInvalidateEvents()
  return useMutation({
    mutationFn: ({ eventId, sourceEventId }: { eventId: number; sourceEventId: number }) =>
      unwrap(api.POST('/api/events/{eventId}/stages/copy', { params: { path: { eventId } }, body: { sourceEventId } })),
    onSuccess: invalidate,
  })
}

export function useSaveStage(eventId: number, stageId?: number) {
  const invalidate = useInvalidateEvents()
  return useMutation({
    mutationFn: (body: Schema<'StageRequest'>) =>
      stageId === undefined
        ? unwrap(api.POST('/api/events/{eventId}/stages', { params: { path: { eventId } }, body }))
        : unwrap(api.PUT('/api/stages/{stageId}', { params: { path: { stageId } }, body })),
    onSuccess: invalidate,
  })
}

export function useDeleteStage() {
  const invalidate = useInvalidateEvents()
  return useMutation({
    mutationFn: (stageId: number) => unwrap(api.DELETE('/api/stages/{stageId}', { params: { path: { stageId } } })),
    onSuccess: invalidate,
  })
}

export function useResultsSheet(eventId: number | undefined) {
  return useQuery({
    queryKey: keys.resultsSheet(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/results-sheet', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

export function useSetResultsSheet(eventId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (url: string | null) =>
      unwrap(api.PUT('/api/events/{eventId}/results-sheet', { params: { path: { eventId } }, body: { url } })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: keys.resultsSheet(eventId) }),
  })
}

// ---- Results (administrators) ----
//
// Previews are mutations, not queries: they're POSTs that the admin starts with a button, and each one is a
// fresh check against the database, so there's nothing worth caching.

export function usePreviewCsv(eventId: number) {
  return useMutation({
    mutationFn: (text: string) =>
      unwrap(api.POST('/api/events/{eventId}/results/import/csv', { params: { path: { eventId } }, body: { text } })),
  })
}

export function usePreviewSheet(eventId: number) {
  return useMutation({
    mutationFn: () => unwrap(api.POST('/api/events/{eventId}/results/import/sheet', { params: { path: { eventId } } })),
  })
}

/**
 * Results feed every stage's results page and the standings. The live connection would refresh them too, but this
 * doesn't depend on it, so the admin who made the change always sees it straight away.
 */
function useInvalidateResults() {
  const queryClient = useQueryClient()
  return () =>
    Promise.all([
      queryClient.invalidateQueries({ queryKey: ['stages'] }),
      queryClient.invalidateQueries({ queryKey: ['events'] }),
    ])
}

/** Teams with no result on stages that have results. Under 'standings', so live updates refresh it too. */
/** Each stage with the runners who declared an early start on it, for the timekeepers. Administrators only. */
export function useEarlyStarters(eventId: number | undefined) {
  return useQuery({
    queryKey: keys.earlyStarters(eventId ?? 0),
    queryFn: () =>
      unwrap(api.GET('/api/events/{eventId}/stages/early-starters', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

export function useMissingResults(eventId: number | undefined) {
  return useQuery({
    queryKey: keys.missingResults(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/results/missing', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

export function useSaveResults(eventId: number) {
  const invalidate = useInvalidateResults()
  return useMutation({
    mutationFn: (results: Schema<'ResultEntry'>[]) =>
      unwrap(api.POST('/api/events/{eventId}/results', { params: { path: { eventId } }, body: { results } })),
    onSuccess: invalidate,
  })
}

export function useSetResult(stageId: number) {
  const invalidate = useInvalidateResults()
  return useMutation({
    // A time; null when no time was taken (counts as the cutoff); or didNotFinish (counts as the cutoff + the event's DNF penalty).
    mutationFn: ({ bibNumber, ...body }: { bibNumber: number } & Schema<'SetResultRequest'>) =>
      unwrap(api.PUT('/api/stages/{stageId}/results/{bibNumber}', { params: { path: { stageId, bibNumber } }, body })),
    onSuccess: invalidate,
  })
}

/** Removes a team's entry on a stage: a runner's time or a "no runner" entry. */
export function useDeleteTeamResult(stageId: number) {
  const invalidate = useInvalidateResults()
  return useMutation({
    mutationFn: (teamId: number) =>
      unwrap(api.DELETE('/api/stages/{stageId}/teams/{teamId}/result', { params: { path: { stageId, teamId } } })),
    onSuccess: invalidate,
  })
}

/**
 * Gives teams with no runner on a stage an entry counted as the cutoff. Without teamIds: every team on the stage
 * that has no entry yet.
 */
export function useAddNoRunner() {
  const invalidate = useInvalidateResults()
  return useMutation({
    mutationFn: ({ stageId, teamIds }: { stageId: number; teamIds?: number[] }) =>
      unwrap(api.POST('/api/stages/{stageId}/no-runner', { params: { path: { stageId } }, body: { teamIds: teamIds ?? null } })),
    onSuccess: invalidate,
  })
}

// ---- Records (administrators) ----

export function useRecordBreakers(eventId: number | undefined) {
  return useQuery({
    queryKey: keys.recordBreakers(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/record-breakers', { params: { path: { eventId: eventId! } } })),
    enabled: eventId !== undefined,
  })
}

export function useSetRecord() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ stageNumber, categoryId, ...body }: { stageNumber: number; categoryId: number } & Schema<'RecordRequest'>) =>
      unwrap(api.PUT('/api/records/{stageNumber}/{categoryId}', { params: { path: { stageNumber, categoryId } }, body })),
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: keys.records }),
        // A new record changes who counts as a record breaker.
        queryClient.invalidateQueries({ queryKey: ['events'] }),
      ]),
  })
}

// ---- Captains' corrections ----
//
// A captain sends a correction to their team's result on a stage; it changes nothing until an administrator
// approves it. Not saved for offline: it's signed-in data.

/** The team's corrections, newest first: the one waiting for approval on each stage, and earlier ones. */
export function useTeamCorrections(teamId: number) {
  return useQuery({
    queryKey: keys.teamCorrections(teamId),
    queryFn: () => unwrap(api.GET('/api/teams/{teamId}/corrections', { params: { path: { teamId } } })),
  })
}

export function useSendCorrection(teamId: number, stageId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: Schema<'CorrectionRequest'>) =>
      unwrap(api.PUT('/api/teams/{teamId}/stages/{stageId}/correction', { params: { path: { teamId, stageId } }, body })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['corrections'] }),
  })
}

export function useWithdrawCorrection(teamId: number, stageId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => unwrap(api.DELETE('/api/teams/{teamId}/stages/{stageId}/correction', { params: { path: { teamId, stageId } } })),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['corrections'] }),
  })
}

/**
 * An event's corrections with one status, newest first. Administrators only. The pending list is checked every
 * minute while a page shows it (the Admin menu's count does), since captains can send one at any time.
 */
export function useEventCorrections(eventId: number | undefined, status: CorrectionStatus = 'Pending', enabled = true) {
  return useQuery({
    queryKey: keys.eventCorrections(eventId ?? 0, status),
    queryFn: () =>
      unwrap(api.GET('/api/events/{eventId}/corrections', { params: { path: { eventId: eventId! }, query: { status } } })),
    enabled: enabled && eventId !== undefined,
    refetchInterval: status === 'Pending' ? 60_000 : false,
  })
}

export function useReviewCorrection() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, approve, reason }: { id: number; approve: boolean; reason?: string }) =>
      approve
        ? unwrap(api.POST('/api/corrections/{correctionId}/approve', { params: { path: { correctionId: id } } }))
        : unwrap(api.POST('/api/corrections/{correctionId}/reject', { params: { path: { correctionId: id } }, body: { reason: reason ?? null } })),
    // Approving changes a result: the live connection refreshes results pages, and this refreshes the lists.
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: ['corrections'] }),
        queryClient.invalidateQueries({ queryKey: ['stages'] }),
        queryClient.invalidateQueries({ queryKey: ['events'] }),
        queryClient.invalidateQueries({ queryKey: ['team-results'] }),
      ]),
  })
}

// ---- Team eligibility (administrators) ----
//
// Did-not-finish and no-runner entries rule a team out on their own. Substitutions wait for the organisers to
// decide: allowed if a runner was injured, otherwise not eligible. They can also rule a team out for another reason.

export type EligibilityDecision = Schema<'EligibilityDecision'>

/** Teams with something to check, or a decision made. Administrators only. */
export function useEligibility(eventId: number | undefined, enabled = true) {
  return useQuery({
    queryKey: keys.eligibility(eventId ?? 0),
    queryFn: () => unwrap(api.GET('/api/events/{eventId}/eligibility', { params: { path: { eventId: eventId! } } })),
    enabled: enabled && eventId !== undefined,
  })
}

/** How many teams have substitutions waiting for a decision. */
export function waitingForDecision(teams: Schema<'TeamEligibilityDto'>[] | undefined) {
  return teams?.filter((t) => t.notEligible === null && t.toDecide.length > 0 && t.decision === 'None').length ?? 0
}

export function useDecideEligibility(eventId: number) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ teamId, decision, note }: { teamId: number; decision: EligibilityDecision; note?: string }) =>
      unwrap(api.PUT('/api/teams/{teamId}/eligibility', { params: { path: { teamId } }, body: { decision, note: note ?? null } })),
    // The leaderboard and team pages change too; the live connection also refreshes them for everyone else.
    onSuccess: () =>
      Promise.all([
        queryClient.invalidateQueries({ queryKey: keys.standings(eventId) }),
        queryClient.invalidateQueries({ queryKey: ['team-results'] }),
      ]),
  })
}
