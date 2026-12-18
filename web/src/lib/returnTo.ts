/**
 * Only follow returnTo if it's a path on this site. Otherwise a link like /login?returnTo=https://evil.example
 * could send people to another site after they sign in (an "open redirect").
 */
export function safeReturnTo(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/my-teams'
}
