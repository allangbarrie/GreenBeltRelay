import { ApiError } from '../api/client'

/** The sign-in pages are limited to a few tries a minute from one connection. */
export const TOO_MANY_ATTEMPTS = 'Too many attempts from this connection. Wait a minute and try again.'

/** Turns a failed request into a plain-English message for the page. */
export function describeError(error: unknown): string {
  if (error instanceof ApiError) {
    switch (error.status) {
      case 401:
        return 'Please sign in to see this page.'
      case 403:
        return "You don't have access to this. Captains can only open their own teams."
      case 404:
        return "We couldn't find that. It may have been removed."
      case 429:
        return TOO_MANY_ATTEMPTS
      default:
        if (error.status >= 500) return 'Something went wrong on the server. Please try again in a moment.'
        return error.message
    }
  }
  return "Couldn't reach the server. Check your connection and try again."
}
