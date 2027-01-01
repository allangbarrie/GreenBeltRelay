import type { Schema } from '../api/client'
import type { StageState } from '../lib/progress'
import { crossing, CROSSING_END, crossingEnd, FINISH, finishPoint, onCrossing, routeStarts, stagePaths, transferPath, wholeRoute } from '../lib/route'

/**
 * The stages in a loop around London, filling in as results arrive. One picture to a screen reader, described in a
 * sentence or two: the stage list below it has the same details as links.
 */
export function RouteMap({ stages, states }: { stages: Schema<'StageDto'>[]; states: Map<number, StageState> }) {
  const ordered = [...stages].sort((a, b) => a.number - b.number)
  return (
    <svg className="route" viewBox="-14 0 914 630" role="img" aria-label={`${describe(ordered, states)} Stage 14 ends at ${CROSSING_END}, and stage 15 starts on the other side of the Dartford Crossing.`}>
      <path className="route__band" d={wholeRoute} />
      <River />
      {/* No line over the bridge: nobody runs across it. */}
      <path className="route__ahead" d={stagePaths.join('')} />
      {ordered.map((stage, i) => states.get(stage.number) === 'done' && <path key={stage.id} className="route__run" d={stagePaths[i]} />)}
      <Bridge />
      <CrossingEnd done={states.get(14) === 'done'} />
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
      {/* Too small for the bridge, so the line carries on over it rather than leaving a gap. */}
      {states.get(14) === 'done' && <path className="route__run" d={transferPath} />}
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

/** Davy Down, where stage 14 ends: a circle like the stages' own, without a number. */
function CrossingEnd({ done }: { done: boolean }) {
  const { x, y } = crossingEnd
  return (
    <g className={`route__stage route__stage--${done ? 'done' : 'todo'}`}>
      <circle cx={x} cy={y} r={14} />
      <text className="route__name" x={x + 38} y={y + 6}>
        {CROSSING_END}
      </text>
    </g>
  )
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

// The Queen Elizabeth II Bridge at Dartford, seen at an angle, with the Thames beneath. It joins the end of stage 14
// to the start of stage 15, but the race doesn't run over it, so its deck is empty. Two tall towers carry the cables, which fan out to the far edge.
const TOWERS = [-15, 15]
const DECK = 37
const FAR_EDGE = -8
const NEAR_EDGE = 9
const edge = (dy: number) => `M${onCrossing(-DECK).x} ${onCrossing(-DECK).y + dy}L${onCrossing(DECK).x} ${onCrossing(DECK).y + dy}`
const cables = TOWERS.flatMap((tower) =>
  [7, 14, 21].flatMap((reach) =>
    [-1, 1]
      // Between the towers the cables meet in the middle; on the outside they reach further.
      .filter((side) => reach <= 14 || side * tower > 0)
      .map((side) => {
        const top = onCrossing(tower)
        const foot = onCrossing(tower + side * reach)
        return `M${top.x} ${top.y - 46 + reach * 0.4}L${foot.x} ${foot.y + FAR_EDGE}`
      }),
  ),
).join('')

/** The Thames, and the bridge's roadway over it. */
function River() {
  const { x, y } = crossing
  return (
    <>
      <path className="route__river" d={`M${x - 100} ${y - 16}C${x - 65} ${y - 34} ${x - 40} ${y - 4} ${x} ${y}S${x + 65} ${y + 14} ${x + 100} ${y - 4}`} />
      <path className="route__deck" d={edge(0)} />
    </>
  )
}

function Bridge() {
  const towers = TOWERS.map((tower) => onCrossing(tower))
  return (
    <g className="route__bridge">
      <path strokeWidth={1.2} d={cables} />
      <path strokeWidth={4} d={towers.map(({ x, y }) => `M${x} ${y - 48}V${y + FAR_EDGE}M${x} ${y + NEAR_EDGE}v9`).join('')} />
      <path strokeWidth={2.5} d={edge(FAR_EDGE) + edge(NEAR_EDGE)} />
    </g>
  )
}
