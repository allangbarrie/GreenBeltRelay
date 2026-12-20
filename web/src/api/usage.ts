import { useEffect, useRef } from 'react'
import { useLocation } from 'react-router'
import { api } from './client'

/** The public results pages, and the privacy page: counted as they are (the API checks the same list). */
const PUBLIC_PAGE = /^\/(stages\/\d{1,9}|teams\/\d{1,9}\/results|leaderboard|teams|privacy)?$/

/** A captain's pages for a team: the team, editing it, and adding or editing runners. */
const CAPTAIN_PAGE = /^\/teams\/(\d{1,9})(\/edit|\/runners\/(new|\d{1,9})|\/stages\/\d{1,9}\/correction)?$/

/**
 * The address to count a page under, or null if it isn't counted. A captain's pages for one team are counted
 * together as /teams/{id}, so the Usage page lists "Captain pages: Hilltop Harriers" once rather than every runner's
 * edit page. Admin pages and sign-in pages aren't counted.
 */
export function countedPath(path: string): string | null {
  if (PUBLIC_PAGE.test(path)) return path
  const captain = CAPTAIN_PAGE.exec(path)
  return captain ? `/teams/${captain[1]}` : null
}

/**
 * Tells the API each time a counted page opens, for the spectator counts on the admin Usage page.
 *
 * The server only sees the first page load: after that React Router switches pages in the browser, so the server
 * has to be told. No cookie or ID is sent; the API counts visitors without one (see Usage/UsageTracker.cs), and
 * ignores administrators. A failed report doesn't matter, so errors are ignored.
 */
export function usePageViews() {
  const { pathname } = useLocation()
  const reported = useRef<string | null>(null)

  useEffect(() => {
    // The ref stops a second report for the same page when React runs effects twice in development.
    const path = countedPath(pathname)
    if (!path || reported.current === pathname) return
    reported.current = pathname
    api.POST('/api/usage/views', { body: { path } }).catch(() => {})
  }, [pathname])
}
