/** ▲2 / ▼1: a team's change of position since the stage before, with the words for screen readers. */
export function Movement({ now, before }: { now: number | null; before: number | null }) {
  if (now === null || before === null || now === before) return null
  const up = now < before
  const change = Math.abs(before - now)
  return (
    <span className={up ? 'move move--up' : 'move move--down'} title={`Was ${before}`}>
      <span aria-hidden="true">
        {up ? '▲' : '▼'}
        {change}
      </span>
      <span className="visually-hidden">
        {up ? 'Up' : 'Down'} {change} from {before}
      </span>
    </span>
  )
}
