import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { useLogin, useMe, useSendSignInCode, useVerifySignInCode } from '../api/queries'
import { TOO_MANY_ATTEMPTS } from '../lib/errors'
import { safeReturnTo } from '../lib/returnTo'

/**
 * Sign in. Captains need only their password. Administrators then get a second step: a code emailed to them, so
 * a guessed or leaked password alone can't change results.
 */
export function LoginPage() {
  const [params] = useSearchParams()
  const returnTo = safeReturnTo(params.get('returnTo'))
  const me = useMe()
  const login = useLogin()
  const sendCode = useSendSignInCode()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [step, setStep] = useState<'password' | 'code'>('password')

  if (me.data) return <Navigate to={returnTo} replace />

  const done = () => navigate(returnTo, { replace: true })

  const submit = (e: FormEvent) => {
    e.preventDefault()
    login.mutate(
      { email, password },
      {
        onSuccess: done,
        onError: (error) => {
          // The password was right, but this account needs the emailed code too.
          if (problemDetail(error) === 'RequiresTwoFactor') {
            setStep('code')
            sendCode.mutate()
          }
        },
      },
    )
  }

  if (step === 'code') {
    return (
      <CodeStep
        email={email}
        sendCode={sendCode}
        onDone={done}
        onStartAgain={() => {
          setStep('password')
          setPassword('')
          login.reset()
        }}
      />
    )
  }

  return (
    <div className="narrow">
      <h1>Sign in</h1>
      <p className="lede">For team captains and race organisers.</p>

      <form className="form" onSubmit={submit} noValidate>
        {login.isError && problemDetail(login.error) !== 'RequiresTwoFactor' && (
          <div className="alert" role="alert">
            {loginErrorMessage(login.error)}
          </div>
        )}
        <label className="field">
          <span>Email</span>
          <input type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label className="field">
          <span>Password</span>
          <input
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </label>
        <button type="submit" className="button" disabled={login.isPending || !email || !password}>
          {login.isPending ? 'Signing in…' : 'Sign in'}
        </button>
      </form>
      <p className="small">
        <Link to="/forgot-password">Forgot your password?</Link>
      </p>
    </div>
  )
}

function CodeStep({
  email,
  sendCode,
  onDone,
  onStartAgain,
}: {
  email: string
  sendCode: ReturnType<typeof useSendSignInCode>
  onDone: () => void
  onStartAgain: () => void
}) {
  const verify = useVerifySignInCode()
  const [code, setCode] = useState('')
  const [trustDevice, setTrustDevice] = useState(false)
  // The password step has expired (it lasts 15 minutes): sign in again from the start.
  const expired = sendCode.error instanceof ApiError && sendCode.error.status === 401

  const submit = (e: FormEvent) => {
    e.preventDefault()
    verify.mutate({ code: code.trim(), trustDevice }, { onSuccess: onDone })
  }

  return (
    <div className="narrow">
      <h1>Check your email</h1>
      <p className="lede">
        Administrators need a second step. We've emailed a 6-digit code to <strong>{email}</strong>.
      </p>

      <form className="form" onSubmit={submit} noValidate>
        {(verify.isError || sendCode.isError) && (
          <div className="alert" role="alert">
            {expired ? 'That took too long. Please sign in again.' : codeErrorMessage(verify.error ?? sendCode.error)}
          </div>
        )}
        {sendCode.isSuccess && !verify.isError && (
          <p className="small muted" role="status">
            Code sent. It works for a few minutes; check your junk folder if it hasn't arrived.
          </p>
        )}
        <label className="field">
          <span>Code</span>
          {/* one-time-code lets phones offer the code from the email or a text. */}
          <input
            className="input--code"
            inputMode="numeric"
            autoComplete="one-time-code"
            maxLength={8}
            required
            value={code}
            onChange={(e) => setCode(e.target.value)}
          />
        </label>
        <label className="checkbox">
          <input type="checkbox" checked={trustDevice} onChange={(e) => setTrustDevice(e.target.checked)} />
          <span>Don't ask for a code on this device for 30 days. Not on a shared computer.</span>
        </label>
        <button type="submit" className="button" disabled={verify.isPending || code.trim().length < 6 || expired}>
          {verify.isPending ? 'Checking…' : 'Sign in'}
        </button>
      </form>
      <p className="small">
        <button type="button" className="link-button" onClick={() => sendCode.mutate()} disabled={sendCode.isPending || expired}>
          Send a new code
        </button>
        {' · '}
        <button type="button" className="link-button" onClick={onStartAgain}>
          Start again
        </button>
      </p>
    </div>
  )
}

/** Identity puts the reason for a refused sign-in in "detail": "Failed", "LockedOut", "RequiresTwoFactor"... */
function problemDetail(error: unknown) {
  return error instanceof ApiError ? error.problem.detail : undefined
}

function loginErrorMessage(error: unknown) {
  if (error instanceof ApiError && error.status === 429) return TOO_MANY_ATTEMPTS
  if (error instanceof ApiError && error.status === 401) {
    return error.problem.detail === 'LockedOut'
      ? 'Too many failed attempts. Your account is locked for 15 minutes.'
      : "That email and password don't match. Please try again."
  }
  return "Couldn't sign in right now. Please try again."
}

function codeErrorMessage(error: unknown) {
  if (error instanceof ApiError && error.status === 429) return TOO_MANY_ATTEMPTS
  if (error instanceof ApiError && error.status === 401) {
    return error.problem.detail === 'LockedOut'
      ? 'Too many wrong codes. Your account is locked for 15 minutes.'
      : "That code isn't right or has expired. Use the newest email, or send a new code."
  }
  return "Couldn't check the code right now. Please try again."
}
