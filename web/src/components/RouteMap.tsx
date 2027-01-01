import type { Schema } from '../api/client'
import type { StageState } from '../lib/progress'
import { crossing, FINISH, finishPoint, routeStarts, stagePaths, wholeRoute } from '../lib/route'

/**
 * The stages in a loop around London, filling in as results arrive. One picture to a screen reader, described in a
 * sentence or two: the stage list below it has the same details as links.
 */
export function RouteMap({ stages, states }: { stages: Schema<'StageDto'>[]; states: Map<number, StageState> }) {
  const ordered = [...stages].sort((a, b) => a.number - b.number)
  return (
    <svg className="route" viewBox="-14 0 914 630" role="img" aria-label={`${describe(ordered, states)} A bridge marks the Dartford Crossing.`}>
      <path className="route__band" d={wholeRoute} />
      <path className="route__ahead" d={wholeRoute} />
      {ordered.map((stage, i) => states.get(stage.number) === 'done' && <path key={stage.id} className="route__run" d={stagePaths[i]} />)}
      <Bridge />
      {ordered.map((stage, i) => {
        const { x, y, label } = routeStarts[i]
        const state = states.get(stage.number) ?? 'todo'
        return (
          <g key={stage.id} className={`route__stage route__stage--${state}`}>
            <circle cx={x} cy={y} r={state === 'next' ? 21 : 14} />
            <text className="route__number" x={x} y={y + 5} textAnchor="middle">
              {stage.number}
            </text>
            <text className="route__name" x={x + label.dx} y={y + label.dy} textAnchor={label.anchor}>
              {i === 0 && 'Start: '}
              {stage.name}
            </text>
          </g>
        )
      })}
      <Finish />
    </svg>
  )
}

/** The same loop in miniature: how far the race has got, the next start and the finish, without names or numbers. */
export function MiniRouteMap({ stages, states }: { stages: Schema<'StageDto'>[]; states: Map<number, StageState> }) {
  const ordered = [...stages].sort((a, b) => a.number - b.number)
  const next = ordered.findIndex((s) => states.get(s.number) === 'next')
  return (
    <svg className="route route--mini" viewBox="120 40 660 560" role="img" aria-label={describe(ordered, states)}>
      <path className="route__band" d={wholeRoute} />
      <path className="route__ahead" d={wholeRoute} />
      {ordered.map((stage, i) => states.get(stage.number) === 'done' && <path key={stage.id} className="route__run" d={stagePaths[i]} />)}
      <g className="route__finish">
        <circle cx={finishPoint.x} cy={finishPoint.y} r={24} />
      </g>
      {next >= 0 && (
        <g className="route__stage route__stage--next">
          <circle cx={routeStarts[next].x} cy={routeStarts[next].y} r={26} />
        </g>
      )}
    </svg>
  )
}

function describe(stages: Schema<'StageDto'>[], states: Map<number, StageState>): string {
  const done = stages.filter((s) => states.get(s.number) === 'done').length
  const next = stages.find((s) => states.get(s.number) === 'next')
  return [
    `Map of the ${stages.length} stages in a loop around London, from ${stages[0].name} to the finish in ${FINISH}.`,
    done === 0 ? 'No results yet.' : done === stages.length ? 'Every stage has results.' : `${done} of ${stages.length} stages have results.`,
    next && `Stage ${next.number}, from ${next.name}, is next.`,
  ]
    .filter(Boolean)
    .join(' ')
}

/** A chequered flag in a circle. */
function Finish() {
  const { x, y } = finishPoint
  return (
    <g className="route__finish">
      <circle cx={x} cy={y} r={18} />
      {[0, 1, 2].flatMap((col) =>
        [0, 1, 2].map((row) => (col + row) % 2 === 0 && <rect key={`${col}${row}`} x={x - 10.5 + col * 7} y={y - 10.5 + row * 7} width={7} height={7} />),
      )}
      <text className="route__name" x={x + 28} y={y + 7}>
        Finish: {FINISH}
      </text>
    </g>
  )
}

// The Queen Elizabeth II Bridge at Dartford: two tall towers, cables fanning out to a gently arched deck, the Thames.
const TOWERS = [-21, 21]
const deckY = (x: number) => crossing.y + 5 * ((x - crossing.x) / 54) ** 2
const cables = TOWERS.flatMap((tower) =>
  [7, 14, 21, 28].flatMap((reach) =>
    [-1, 1]
      // Between the towers the cables meet in the middle; on the outside they reach further.
      .filter((side) => reach <= 21 || side * tower > 0)
      .map((side) => {
        const foot = crossing.x + tower + side * reach
        return `M${crossing.x + tower} ${crossing.y - 36 + reach * 0.35}L${foot} ${deckY(foot)}`
      }),
  ),
).join('')

function Bridge() {
  const { x, y } = crossing
  return (
    <g className="route__bridge">
      <path strokeWidth={1.3} d={cables} />
      <path strokeWidth={4} d={TOWERS.map((tower) => `M${x + tower} ${y - 38}V${y + 14}`).join('')} />
      <path strokeWidth={4} d={`M${x - 54} ${y + 5}Q${x} ${y - 5} ${x + 54} ${y + 5}`} />
      <path className="route__water" strokeWidth={2} d={`M${x - 52} ${y + 16}q6.5 -5 13 0${'t13 0'.repeat(7)}`} />
    </g>
  )
}
