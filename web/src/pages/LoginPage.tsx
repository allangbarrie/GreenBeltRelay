import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { ApiError } from '../api/client'
import { useLogin, useMe } from '../api/queries'
import { safeReturnTo } from '../lib/returnTo'

export function LoginPage() {
  const [params] = useSearchParams()
  const returnTo = safeReturnTo(params.get('returnTo'))
  const me = useMe()
  const login = useLogin()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  if (me.data) return <Navigate to={returnTo} replace />

  const submit = (e: FormEvent) => {
    e.preventDefault()
    login.mutate({ email, password }, { onSuccess: () => navigate(returnTo, { replace: true }) })
  }

  return (
    <div className="narrow">
      <h1>Sign in</h1>
      <p className="lede">For team captains and race organisers.</p>

      <form className="form" onSubmit={submit} noValidate>
        {login.isError && (
          <div className="alert" role="alert">
            {loginErrorMessage(login.error)}
          </div>
        )}
        <label className="field">
          <span>Email</span>
          <input
            type="email"
            autoComplete="username"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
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

function loginErrorMessage(error: unknown) {
  if (error instanceof ApiError && error.status === 401) {
    // Identity puts the reason in "detail": "Failed" or "LockedOut".
    return error.problem.detail === 'LockedOut'
      ? 'Too many failed attempts. Your account is locked for 15 minutes.'
      : "That email and password don't match. Please try again."
  }
  return "Couldn't sign in right now. Please try again."
}
