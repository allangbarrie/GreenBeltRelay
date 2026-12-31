import { useState, type FormEvent } from 'react'
import type { Schema } from '../../api/client'
import { useCreateUser, useDeleteUser, useMe, useSendInvites, useSetPassword, useSetRole, useUsers } from '../../api/queries'
import { FormAlert, SelectField, TextField } from '../../components/Fields'
import { ErrorMessage, Loading } from '../../components/Status'
import { formatDayMonth } from '../../lib/dates'
import { fieldErrors, formError } from '../../lib/forms'

const ROLES = ['Captain', 'Administrator'] as const
const PASSWORD_RULES = 'At least 8 characters, with upper and lower case letters and a number.'

export function AdminAccountsPage() {
  const users = useUsers()
  const me = useMe()
  const setRole = useSetRole()
  const deleteUser = useDeleteUser()
  const sendInvites = useSendInvites()
  const [passwordFor, setPasswordFor] = useState<string | null>(null)

  if (users.isPending) return <Loading />
  if (users.isError) return <ErrorMessage error={users.error} />

  const remove = (user: Schema<'UserDto'>) => {
    const teams = user.teams.length ? ` They will be removed as captain of ${user.teams.map((t) => t.name).join(', ')}.` : ''
    if (window.confirm(`Delete the account ${user.email}?${teams}`)) deleteUser.mutate(user.id)
  }

  // Captains added from a team list have no password until they follow their invite. "Send invites" emails the
  // ones not invited yet (the same rule the API uses when no accounts are named).
  const notInvited = users.data.filter((u) => !u.hasPassword && !u.invitedAt && u.roles.includes('Captain'))
  const inviteAll = () => {
    const n = notInvited.length
    if (window.confirm(`Email ${n} captain${n === 1 ? '' : 's'} a link to choose their password?`)) sendInvites.mutate(undefined)
  }

  return (
    <>
      <h1>Accounts</h1>
      <p className="lede">Team captains and race organisers. People can't sign themselves up; add them here.</p>

      <CreateAccountForm />

      <div className="section-heading">
        <h2>Accounts ({users.data.length})</h2>
        {notInvited.length > 0 && (
          <button type="button" className="button" onClick={inviteAll} disabled={sendInvites.isPending}>
            {sendInvites.isPending ? 'Sending…' : `Send invites (${notInvited.length})`}
          </button>
        )}
      </div>
      <FormAlert message={formError(setRole.error ?? deleteUser.error ?? sendInvites.error)} />
      {sendInvites.data && <InvitesSent result={sendInvites.data} />}
      <div className="table-wrap">
        <table className="accounts">
          <thead>
            <tr>
              <th scope="col">Email</th>
              <th scope="col">Role</th>
              <th scope="col">Captain of</th>
              <th scope="col">Sign-in</th>
              <th scope="col">
                <span className="visually-hidden">Actions</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {users.data.map((user) => {
              const isMe = user.id === me.data?.id
              return (
                <tr key={user.id}>
                  <td className="accounts__email">
                    {user.email}
                    {isMe && <span className="badge">You</span>}
                    {user.lockedOut && (
                      <span className="badge badge--warn" title="Too many wrong passwords. Setting a new password unlocks it.">
                        Locked
                      </span>
                    )}
                  </td>
                  <td>
                    <select
                      aria-label={`Role for ${user.email}`}
                      value={user.roles[0] ?? ''}
                      disabled={isMe || setRole.isPending}
                      title={isMe ? "You can't change your own role" : undefined}
                      onChange={(e) => setRole.mutate({ userId: user.id, role: e.target.value })}
                    >
                      {ROLES.map((r) => (
                        <option key={r}>{r}</option>
                      ))}
                    </select>
                  </td>
                  <td className="wrap">{user.teams.map((t) => t.name).join(', ') || '—'}</td>
                  <td>
                    <SignInStatus user={user} />
                  </td>
                  <td className="actions">
                    {!user.hasPassword && (
                      <button
                        type="button"
                        className="button button--quiet button--small"
                        onClick={() => sendInvites.mutate([user.id])}
                        disabled={sendInvites.isPending}
                      >
                        {user.invitedAt ? 'Resend invite' : 'Send invite'}
                        <span className="visually-hidden"> to {user.email}</span>
                      </button>
                    )}
                    <button type="button" className="button button--quiet button--small" onClick={() => setPasswordFor(user.id)}>
                      Set password<span className="visually-hidden"> for {user.email}</span>
                    </button>
                    {!isMe && (
                      <button
                        type="button"
                        className="button button--quiet button--small button--danger-quiet"
                        onClick={() => remove(user)}
                        disabled={deleteUser.isPending}
                      >
                        Delete<span className="visually-hidden"> {user.email}</span>
                      </button>
                    )}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>

      {passwordFor && (
        <SetPasswordForm
          user={users.data.find((u) => u.id === passwordFor)!}
          onDone={() => setPasswordFor(null)}
        />
      )}
    </>
  )
}

function SignInStatus({ user }: { user: Schema<'UserDto'> }) {
  if (user.hasPassword) return <>Active</>
  if (user.invitedAt) return <span className="muted">Invited {formatDayMonth(user.invitedAt)}</span>
  return <span className="badge badge--warn">Invite not sent</span>
}

function InvitesSent({ result }: { result: Schema<'SendInvitesDto'> }) {
  if (!result.emailWorking) {
    return (
      <p className="alert" role="alert">
        Email isn't set up on the server, so no invites went out. Set a starting password for these captains instead, or ask whoever runs
        the site to set up email.
      </p>
    )
  }
  return (
    <p className="alert alert--info" role="status">
      {result.sent === 0 ? 'No invites to send.' : `Sent ${result.sent} invite${result.sent === 1 ? '' : 's'}.`}
      {result.alreadyActive > 0 && ` ${result.alreadyActive} already had a password, so weren't sent one.`} The link in each invite
      works for 48 hours; if it runs out, they can use “Forgot your password?” on the sign-in page.
    </p>
  )
}

function CreateAccountForm() {
  const create = useCreateUser()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [role, setRole] = useState<string>('Captain')
  const errors = fieldErrors(create.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    create.mutate(
      { email: email.trim(), password, role },
      {
        onSuccess: () => {
          setEmail('')
          setPassword('')
        },
      },
    )
  }

  return (
    <details className="panel">
      <summary>Add an account</summary>
      <form className="form form--grid" onSubmit={submit} noValidate>
        <FormAlert message={formError(create.error)} />
        <TextField
          label="Email"
          type="email"
          autoComplete="off"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          error={errors.email}
        />
        <TextField
          label="Starting password"
          type="password"
          autoComplete="new-password"
          hint={`${PASSWORD_RULES} Share it with them privately.`}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          error={errors.password}
        />
        <SelectField label="Role" value={role} onChange={(e) => setRole(e.target.value)} error={errors.role}>
          {ROLES.map((r) => (
            <option key={r}>{r}</option>
          ))}
        </SelectField>
        <div className="form__actions">
          <button type="submit" className="button" disabled={create.isPending || !email.trim() || !password}>
            {create.isPending ? 'Adding…' : 'Add account'}
          </button>
        </div>
      </form>
    </details>
  )
}

function SetPasswordForm({ user, onDone }: { user: Schema<'UserDto'>; onDone: () => void }) {
  const setPassword = useSetPassword()
  const [password, setValue] = useState('')
  const errors = fieldErrors(setPassword.error)

  const submit = (e: FormEvent) => {
    e.preventDefault()
    setPassword.mutate({ userId: user.id, newPassword: password }, { onSuccess: onDone })
  }

  return (
    <section className="panel" aria-labelledby="set-password-heading">
      <h2 id="set-password-heading">Set a new password for {user.email}</h2>
      <form className="form" onSubmit={submit} noValidate>
        <FormAlert message={formError(setPassword.error)} />
        <TextField
          label="New password"
          type="password"
          autoComplete="new-password"
          hint={`${PASSWORD_RULES} This also unlocks a locked account.`}
          value={password}
          onChange={(e) => setValue(e.target.value)}
          error={errors.newPassword}
          autoFocus
        />
        <div className="form__actions">
          <button type="submit" className="button" disabled={setPassword.isPending || !password}>
            {setPassword.isPending ? 'Saving…' : 'Set password'}
          </button>
          <button type="button" className="link-button" onClick={onDone}>
            Cancel
          </button>
        </div>
      </form>
    </section>
  )
}
