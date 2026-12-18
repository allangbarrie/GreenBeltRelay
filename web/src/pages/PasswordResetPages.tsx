import { useState, type FormEvent } from 'react'
import { Link, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { useForgotPassword, useResetPassword } from '../api/queries'
import { describeError } from '../lib/errors'

/** Step 1: enter your email, and a link to choose a new password is emailed to you. */
export function ForgotPasswordPage() {
  const forgot = useForgotPassword()
  const [email, setEmail] = useState('')

  const submit = (e: FormEvent) => {
    e.preventDefault()
    forgot.mutate(email.trim())
  }

  return (
    <div className="narrow">
      <h1>Forgot your password?</h1>
      {forgot.isSuccess ? (
        <p role="status">
          If <strong>{email.trim()}</strong> has an account, an email with a link to choose a new password is on its way.
          Check your junk folder if it doesn't arrive in a few minutes.
        </p>
      ) : (
        <form className="form" onSubmit={submit} noValidate>
          <p className="lede">Enter the email address you sign in with, and we'll send you a link to choose a new password.</p>
          {forgot.isError && (
            <div className="alert" role="alert">
              {describeError(forgot.error)}
            </div>
          )}
          <label className="field">
            <span>Email</span>
            <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} />
          </label>
          <button type="submit" className="button" disabled={forgot.isPending || !email.trim()}>
            {forgot.isPending ? 'Sending…' : 'Send the link'}
          </button>
        </form>
      )}
      <p className="small">
        <Link to="/login">Back to sign in</Link>
      </p>
    </div>
  )
}

/** Step 2: the emailed link opens this page with the email and a one-time code in the address. */
export function ResetPasswordPage() {
  const [params] = useSearchParams()
  const email = params.get('email') ?? ''
  const code = params.get('code') ?? ''
  const reset = useResetPassword()
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const mismatch = confirm.length > 0 && confirm !== password

  if (!email || !code) {
    return (
      <div className="narrow">
        <h1>Choose a new password</h1>
        <p>This link isn't complete. Open the link from the email again, or ask for a new one.</p>
        <p>
          <Link to="/forgot-password">Ask for a new link</Link>
        </p>
      </div>
    )
  }

  const submit = (e: FormEvent) => {
    e.preventDefault()
    if (!mismatch) reset.mutate({ email, resetCode: code, newPassword: password })
  }

  return (
    <div className="narrow">
      <h1>Choose a new password</h1>
      {reset.isSuccess ? (
        <>
          <p role="status">Your password has been changed.</p>
          <p>
            <Link className="button" to="/login">
              Sign in
            </Link>
          </p>
        </>
      ) : (
        <form className="form" onSubmit={submit} noValidate>
          <p className="lede">
            For <strong>{email}</strong>. At least 8 characters, with an upper-case letter, a lower-case letter and a
            number.
          </p>
          {reset.isError && <ResetErrors error={reset.error} />}
          <label className="field">
            <span>New password</span>
            <input type="password" autoComplete="new-password" required value={password} onChange={(e) => setPassword(e.target.value)} />
          </label>
          <label className="field">
            <span>New password again</span>
            <input
              type="password"
              autoComplete="new-password"
              required
              value={confirm}
              onChange={(e) => setConfirm(e.target.value)}
              aria-invalid={mismatch || undefined}
            />
            {mismatch && <span className="field__error">The two passwords don't match.</span>}
          </label>
          <button type="submit" className="button" disabled={reset.isPending || !password || mismatch || confirm !== password}>
            {reset.isPending ? 'Saving…' : 'Save new password'}
          </button>
        </form>
      )}
    </div>
  )
}

/**
 * Identity reports problems keyed by error code rather than by field: "InvalidToken" for a used or expired link,
 * "PasswordTooShort" and so on for a weak password.
 */
function ResetErrors({ error }: { error: unknown }) {
  const errors = error instanceof ApiError ? error.problem.errors : undefined
  if (!errors) {
    return (
      <div className="alert" role="alert">
        {describeError(error)}
      </div>
    )
  }
  if ('InvalidToken' in errors) {
    return (
      <div className="alert" role="alert">
        This link has expired or has already been used. <Link to="/forgot-password">Ask for a new one</Link>.
      </div>
    )
  }
  return (
    <div className="alert" role="alert">
      <ul>
        {Object.values(errors)
          .flat()
          .map((message) => (
            <li key={message}>{message}</li>
          ))}
      </ul>
    </div>
  )
}
