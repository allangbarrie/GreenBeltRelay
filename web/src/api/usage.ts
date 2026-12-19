import { useEffect, useRef } from 'react'
import { useLocation } from 'react-router'
import { api } from './client'

/** The public results pages: only these are counted (the API checks the same list). */
const PUBLIC_PAGE = /^\/(stages\/\d{1,9}|teams\/\d{1,9}\/results|leaderboard|mountains|records|teams)?$/

export function isPublicPage(path: string) {
  return PUBLIC_PAGE.test(path)
}

/**
 * Tells the API each time a public page opens, for the spectator counts on the admin Usage page.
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
    if (!isPublicPage(pathname) || reported.current === pathname) return
    reported.current = pathname
    api.POST('/api/usage/views', { body: { path: pathname } }).catch(() => {})
  }, [pathname])
}
