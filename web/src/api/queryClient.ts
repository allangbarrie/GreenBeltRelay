import { QueryCache, QueryClient } from '@tanstack/react-query'
import { ApiError } from './client'
import { keys } from './queries'

export const queryClient: QueryClient = new QueryClient({
  queryCache: new QueryCache({
    // If any request comes back 401 the sign-in cookie has expired or been revoked (e.g. an admin changed
    // this user's role). Mark the user as signed out; RequireAuth then sends them to the sign-in page.
    onError: (error, query) => {
      if (error instanceof ApiError && error.status === 401 && query.queryKey[0] !== keys.me[0]) {
        queryClient.setQueryData(keys.me, null)
      }
    },
  }),
  defaultOptions: {
    queries: {
      staleTime: 30_000, // treat data as fresh for 30s before refetching in the background
      // Retrying a 4xx can't help (not found, forbidden...). Retry other failures once, e.g. a dropped connection.
      retry: (failureCount, error) =>
        !(error instanceof ApiError && error.status >= 400 && error.status < 500) && failureCount < 1,
    },
  },
})
