import { setFavouriteTeam, useFavouriteTeam } from '../lib/favourite'

/** "☆ Follow" / "★ Following": a toggle button, so screen readers announce it as pressed or not. */
export function FollowButton({ team }: { team: { id: number; name: string; eventId: number } }) {
  const favourite = useFavouriteTeam()
  const following = favourite?.id === team.id
  return (
    <button
      type="button"
      className={following ? 'button button--small' : 'button button--quiet button--small'}
      aria-pressed={following}
      onClick={() => setFavouriteTeam(following ? null : { id: team.id, name: team.name, eventId: team.eventId })}
      title={following ? 'Stop following this team' : 'Pin this team: it opens first and is highlighted in the results'}
    >
      <span aria-hidden="true">{following ? '★' : '☆'}</span> {following ? 'Following' : 'Follow'}
    </button>
  )
}

/** Marks the followed team in a list. */
export function FollowingBadge() {
  return (
    <span className="badge badge--following">
      <span aria-hidden="true">★ </span>Following
    </span>
  )
}
