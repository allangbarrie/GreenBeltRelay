import { describeError } from '../lib/errors'

export function Loading({ label = 'Loading…' }: { label?: string }) {
  return (
    <p className="status" role="status">
      {label}
    </p>
  )
}

/** Shows an error from a failed request in plain words. */
export function ErrorMessage({ error }: { error: unknown }) {
  return (
    <div className="alert" role="alert">
      {describeError(error)}
    </div>
  )
}
