// The API sends durations as .NET TimeSpan strings: "01:22:30", or "1.03:41:05" (1 day 3h 41m 5s)
// once they pass 24 hours, sometimes with fractional seconds ("01:22:30.5000000").

const TIMESPAN = /^(-)?(?:(\d+)\.)?(\d{1,2}):(\d{2}):(\d{2})(?:\.\d+)?$/

/** Parses a TimeSpan string into whole seconds, or null if it isn't one. */
export function parseDuration(value: string | null | undefined): number | null {
  const match = value ? TIMESPAN.exec(value.trim()) : null
  if (!match) return null
  const [, minus, days, hours, minutes, seconds] = match
  const total = Number(days ?? 0) * 86_400 + Number(hours) * 3_600 + Number(minutes) * 60 + Number(seconds)
  return minus ? -total : total
}

/** "1:22:30"; hours keep counting past 24 ("27:41:05"), as relay totals need. Empty for missing values. */
export function formatDuration(value: string | null | undefined): string {
  const total = parseDuration(value)
  if (total === null) return ''
  const sign = total < 0 ? '-' : ''
  const abs = Math.abs(total)
  const h = Math.floor(abs / 3_600)
  const m = Math.floor((abs % 3_600) / 60)
  const s = abs % 60
  return `${sign}${h}:${pad(m)}:${pad(s)}`
}

/** A gap to the leader: "+1:18" under an hour, "+1:02:05" above, and blank for the leader themselves. */
export function formatGap(value: string | null | undefined): string {
  const total = parseDuration(value)
  if (!total) return ''
  const h = Math.floor(total / 3_600)
  const m = Math.floor((total % 3_600) / 60)
  const s = total % 60
  return h > 0 ? `+${h}:${pad(m)}:${pad(s)}` : `+${m}:${pad(s)}`
}

function pad(n: number) {
  return n.toString().padStart(2, '0')
}

const ENTERED = /^(\d{1,2}):([0-5]\d):([0-5]\d)$/

/**
 * Turns a time typed as h:mm:ss ("1:02:44") into the TimeSpan text the API reads ("01:02:44"),
 * or null if it isn't one. Stage times and cutoffs are under 24 hours.
 */
export function toTimeSpan(text: string): string | null {
  const match = ENTERED.exec(text.trim())
  if (!match) return null
  const [, h, m, s] = match
  if (Number(h) > 23 || Number(h) + Number(m) + Number(s) === 0) return null
  return `${h.padStart(2, '0')}:${m}:${s}`
}
