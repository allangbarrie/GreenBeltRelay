import { useOnline, useRefreshFailing, useShownResultsMissing, useShownResultsTime } from '../lib/online'

const timeFormat = new Intl.DateTimeFormat('en-GB', { weekday: 'short', hour: '2-digit', minute: '2-digit' })

/**
 * "You're offline. Showing results saved at Sat 14:32." Shown above every page while there's no connection, or
 * while the results can't be refreshed, so nobody mistakes old results for the latest.
 */
export function OfflineNotice() {
  const online = useOnline()
  const failing = useRefreshFailing()
  const shownAt = useShownResultsTime()
  const missing = useShownResultsMissing()
  if (online && !failing) return null
  return (
    <div className="offline-notice" role="status">
      <strong>{online ? "Can't reach the results right now." : "You're offline."}</strong>{' '}
      {missing || !shownAt
        ? "This page hasn't been opened on this device before, so nothing is saved to show. Pages you've opened before still work."
        : `Showing results saved at ${timeFormat.format(shownAt)}. They'll update when the connection is back.`}
    </div>
  )
}
