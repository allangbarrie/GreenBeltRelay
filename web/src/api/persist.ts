import { createSyncStoragePersister } from '@tanstack/query-sync-storage-persister'
import type { Query } from '@tanstack/react-query'
import type { PersistQueryClientOptions } from '@tanstack/react-query-persist-client'

// The last results the app showed are saved in the browser (localStorage), so with no signal, at a finish in the
// hills, the pages still open with what was last seen, marked with when it was fetched. TanStack Query does the
// work: it writes its cache out after changes and reads it back at startup.
//
// Only public results are saved: queries marked meta: { persist: true } in queries.ts. Nothing from signed-in
// pages (runners' details, accounts) is written to the device.

const DAY = 24 * 60 * 60 * 1000

export const persistOptions: Omit<PersistQueryClientOptions, 'queryClient'> = {
  persister: createSyncStoragePersister({
    storage: typeof window === 'undefined' ? undefined : window.localStorage,
    key: 'gbr:results-cache',
    throttleTime: 2000, // write at most every 2s while results stream in
  }),
  maxAge: 7 * DAY, // older saved results are thrown away: last year's race isn't useful
  // If the API's data shapes have changed since the results were saved, start afresh rather than show something broken.
  buster: __API_SCHEMA_HASH__,
  dehydrateOptions: { shouldDehydrateQuery: isSaved },
}

/** Saved for offline: public results that loaded successfully. */
export function isSaved(query: Query) {
  return query.state.status === 'success' && query.meta?.persist === true
}
