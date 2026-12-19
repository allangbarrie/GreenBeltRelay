import type { Schema } from '../../api/client'
import { useUsage } from '../../api/queries'
import { ErrorMessage, Loading } from '../../components/Status'
import { formatShortDate } from '../../lib/dates'

/** How many spectators use the public results pages. */
export function AdminUsagePage() {
  const usage = useUsage()

  if (usage.isPending) return <Loading />
  if (usage.isError) return <ErrorMessage error={usage.error} />

  const { watchingNow, days } = usage.data
  const latest = days[0]

  return (
    <>
      <h1>Usage</h1>
      <p className="lede">
        Spectators on the public results pages. Anyone signed in (organisers and captains) isn&apos;t counted. No
        cookies are used, so visitors are an estimate: people sharing a network and browser count once, and a phone
        switching from Wi-Fi to mobile data counts twice.
      </p>

      <dl className="stats">
        <div>
          <dt>Watching now</dt>
          <dd>{watchingNow}</dd>
          <dd className="stats__note">Pages open with live results</dd>
        </div>
        {latest && (
          <>
            <div>
              <dt>Visitors</dt>
              <dd>{latest.visitors}</dd>
              <dd className="stats__note">{formatShortDate(latest.date)}</dd>
            </div>
            <div>
              <dt>Page views</dt>
              <dd>{latest.pageViews}</dd>
              <dd className="stats__note">{formatShortDate(latest.date)}</dd>
            </div>
            <div>
              <dt>Most watching at once</dt>
              <dd>{latest.peakWatching}</dd>
              <dd className="stats__note">{formatShortDate(latest.date)}</dd>
            </div>
          </>
        )}
      </dl>

      <h2>By day</h2>
      {days.length === 0 ? (
        <p className="muted">No spectators yet.</p>
      ) : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th scope="col">Day</th>
                <th scope="col" className="num">
                  Visitors
                </th>
                <th scope="col" className="num">
                  Page views
                </th>
                <th scope="col" className="num">
                  Most watching at once
                </th>
                <th scope="col">Pages</th>
              </tr>
            </thead>
            <tbody>
              {days.map((day) => (
                <DayRow key={day.date} day={day} />
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="muted small">
        Days run midnight to midnight, UK time. Counts are saved once a minute; this page refreshes every 15 seconds.
      </p>
    </>
  )
}

function DayRow({ day }: { day: Schema<'UsageDayDto'> }) {
  return (
    <tr>
      <td>{formatShortDate(day.date)}</td>
      <td className="num">{day.visitors}</td>
      <td className="num">{day.pageViews}</td>
      <td className="num">{day.peakWatching}</td>
      <td>
        {day.pages.length > 0 && (
          <details>
            <summary>
              {day.pages.length} {day.pages.length === 1 ? 'page' : 'pages'}
            </summary>
            <ul className="page-views">
              {day.pages.map((page) => (
                <li key={page.path}>
                  <span>{page.label}</span> <span className="num">{page.views}</span>
                </li>
              ))}
            </ul>
          </details>
        )}
      </td>
    </tr>
  )
}
