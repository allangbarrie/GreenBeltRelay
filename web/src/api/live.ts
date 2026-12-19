import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr'
import { useQueryClient, type QueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { keys } from './queries'

/** What the API's ResultsHub sends when results change. An empty stageIds means "any stage". */
export interface ResultsChangedMessage {
  eventId: number
  stageIds: number[]
}

export type LiveStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

/**
 * The server says *what* changed and TanStack Query refetches it through the normal API, but only for pages
 * that are open: invalidating a query nobody is showing just marks it stale for next time.
 */
export function invalidateForResults(queryClient: QueryClient, message: ResultsChangedMessage) {
  const stageQueries =
    message.stageIds.length > 0
      ? message.stageIds.map((stageId) => queryClient.invalidateQueries({ queryKey: keys.stageResults(stageId) }))
      : [queryClient.invalidateQueries({ queryKey: ['stages'] })]
  return Promise.all([
    ...stageQueries,
    queryClient.invalidateQueries({ queryKey: keys.standings(message.eventId) }),
    queryClient.invalidateQueries({ queryKey: ['team-results'] }),
  ])
}

/** After a dropped connection, messages may have been missed: refresh everything results-related. */
function invalidateAllResults(queryClient: QueryClient) {
  return Promise.all([
    queryClient.invalidateQueries({ queryKey: ['stages'] }),
    queryClient.invalidateQueries({ queryKey: ['events'] }),
    queryClient.invalidateQueries({ queryKey: ['team-results'] }),
  ])
}

const RETRY_MS = 10_000

/**
 * Keeps one SignalR connection to /hubs/results open while the app is open, and refreshes results when told to.
 * Mounted once, in the layout. Returns the connection status for the "Live" indicator.
 */
export function useLiveResults(): LiveStatus {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<LiveStatus>('connecting')

  useEffect(() => {
    let stopped = false
    let retry: ReturnType<typeof setTimeout> | undefined

    // withAutomaticReconnect retries a dropped connection (after 0, 2, 10 and 30 seconds) and then gives up;
    // the first connection isn't retried by SignalR at all, so start() below has its own retry.
    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl('/hubs/results')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()

    connection.on('ResultsChanged', (message: ResultsChangedMessage) => void invalidateForResults(queryClient, message))
    connection.onreconnecting(() => setStatus('reconnecting'))
    connection.onreconnected(() => {
      setStatus('live')
      void invalidateAllResults(queryClient)
    })
    connection.onclose(() => {
      if (stopped) return
      setStatus('offline')
      retry = setTimeout(start, RETRY_MS)
    })

    async function start() {
      try {
        await connection.start()
        if (stopped) return
        setStatus('live')
        void invalidateAllResults(queryClient) // anything that changed while we were connecting
      } catch {
        if (stopped || connection.state !== HubConnectionState.Disconnected) return
        setStatus('offline')
        retry = setTimeout(start, RETRY_MS)
      }
    }

    void start()

    return () => {
      // Runs when the layout unmounts (and once straight away in development, where React mounts effects twice
      // to catch missing clean-ups like this one).
      stopped = true
      clearTimeout(retry)
      void connection.stop()
    }
  }, [queryClient])

  return status
}
