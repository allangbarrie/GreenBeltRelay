const shortDate = new Intl.DateTimeFormat('en-GB', {
  weekday: 'short',
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  timeZone: 'UTC',
})

/**
 * "Sat 15 May 2027" from the API's "2027-05-15". A date has no time of day or zone, so it's read and
 * formatted as UTC; read as local midnight, it could show as the day before for someone west of Greenwich.
 */
export function formatShortDate(isoDate: string) {
  return shortDate.format(new Date(`${isoDate}T00:00:00Z`))
}
