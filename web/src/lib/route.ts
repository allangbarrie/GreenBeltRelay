// The route around London, for the map on the home page. Places are approximate and joined by a smooth line: the map
// shows the order of the stages and how far the race has got, not the exact footpaths.

/** Where the last stage ends. Each stage's own name is where it starts. */
export const FINISH = 'Bushy Park'

interface Place {
  lat: number
  lon: number
  /** Where the name sits, when beside or above its circle would cover the line or another name. */
  label?: Label
}

interface Label {
  anchor: 'start' | 'middle' | 'end'
  dx: number
  dy: number
}

const ABOVE: Label = { anchor: 'middle', dx: 0, dy: -38 }

/** Where each stage starts, in order. Names aren't here: they come from the event, so an organiser can change them. */
const places: Place[] = [
  { lat: 51.403, lon: -0.338, label: { anchor: 'start', dx: -20, dy: -32 } }, // Hampton Court
  { lat: 51.433, lon: -0.517 }, // Staines
  { lat: 51.49, lon: -0.65 }, // Boveney Church
  { lat: 51.585, lon: -0.735 }, // Little Marlow
  { lat: 51.68, lon: -0.735 }, // Great Kingshill
  { lat: 51.703, lon: -0.49, label: ABOVE }, // Chipperfield
  { lat: 51.752, lon: -0.34 }, // St Albans
  { lat: 51.785, lon: -0.14 }, // Letty Green
  { lat: 51.752, lon: 0.01, label: { anchor: 'start', dx: 18, dy: -26 } }, // Dobbs Weir
  { lat: 51.66, lon: 0.035, label: { anchor: 'middle', dx: 0, dy: 50 } }, // High Beach
  { lat: 51.695, lon: 0.195, label: ABOVE }, // Toot Hill
  { lat: 51.692, lon: 0.315 }, // Blackmore
  { lat: 51.6, lon: 0.325 }, // Thorndon Park
  // These two are moved apart, east and west, so the bridge between them slopes and the race is seen to go over it.
  { lat: 51.538, lon: 0.34 }, // Cranham
  { lat: 51.445, lon: 0.179 }, // Stone Lodge
  { lat: 51.36, lon: 0.19 }, // Lullingstone Park
  { lat: 51.295, lon: 0.03 }, // Tatsfield
  { lat: 51.265, lon: -0.15, label: ABOVE }, // Merstham
  { lat: 51.255, lon: -0.322 }, // Burford Bridge
  { lat: 51.235, lon: -0.45 }, // West Hanger
  { lat: 51.3, lon: -0.49 }, // Ripley
  { lat: 51.385, lon: -0.43, label: { anchor: 'start', dx: 12, dy: 40 } }, // Walton Bridge
]

/** The map only fits the usual route: with more or fewer stages, the home page shows the list on its own. */
export const ROUTE_STAGES = places.length

export interface Point {
  x: number
  y: number
}

const SCALE = 900
// At London's latitude a degree of longitude is about 0.62 as long as a degree of latitude.
const LON_SQUASH = 0.6225
const starts: Point[] = places.map(({ lat, lon }) => ({
  x: (lon + 0.735) * LON_SQUASH * SCALE + 150,
  y: (51.785 - lat) * SCALE + 70,
}))

/** Bushy Park is next to Hampton Court, so the finish is drawn a little further east to keep both readable. */
export const finishPoint: Point = { x: starts[0].x + 54, y: starts[0].y - 2 }

const centre: Point = {
  x: starts.reduce((sum, p) => sum + p.x, 0) / starts.length,
  y: starts.reduce((sum, p) => sum + p.y, 0) / starts.length,
}

/** Names sit on the outside of the loop: above, below or beside their circle. */
function labelFor(point: Point, place: Place): Label {
  if (place.label) return place.label
  const dx = point.x - centre.x
  const dy = point.y - centre.y
  const across = dx / Math.hypot(dx, dy)
  if (Math.abs(across) < 0.42) return { anchor: 'middle', dx: 0, dy: dy > 0 ? 50 : -38 }
  return across > 0 ? { anchor: 'start', dx: 38, dy: 6 } : { anchor: 'end', dx: -38, dy: 6 }
}

export const routeStarts = starts.map((point, i) => ({ ...point, label: labelFor(point, places[i]) }))

/** Stage 14 crosses the Thames by the Dartford Crossing, drawn as a straight bridge between its two ends. */
const CROSSING_STAGE = 13 // counting from 0

const line: Point[] = [...starts, finishPoint]
const at = (i: number) => line[Math.max(0, Math.min(line.length - 1, i))]
const n = (value: number) => value.toFixed(1)

/** One stage's stretch of line, as an SVG curve from its start to the next stage's (a Catmull-Rom spline). */
function curve(i: number): string {
  const [before, from, to, after] = [at(i - 1), at(i), at(i + 1), at(i + 2)]
  if (i === CROSSING_STAGE) return `L${n(to.x)} ${n(to.y)}`
  // The last stage passes below Hampton Court rather than through it.
  if (i === starts.length - 1) return `C${n(from.x + 24)} ${n(from.y + 24)} ${n(to.x - 22)} ${n(to.y + 44)} ${n(to.x)} ${n(to.y)}`
  return (
    `C${n(from.x + (to.x - before.x) / 6)} ${n(from.y + (to.y - before.y) / 6)} ` +
    `${n(to.x - (after.x - from.x) / 6)} ${n(to.y - (after.y - from.y) / 6)} ${n(to.x)} ${n(to.y)}`
  )
}

/** Each stage's own piece of the line, so a stage with results can be drawn solid. */
export const stagePaths = starts.map((from, i) => `M${n(from.x)} ${n(from.y)}${curve(i)}`)

export const wholeRoute = `M${n(starts[0].x)} ${n(starts[0].y)}${starts.map((_, i) => curve(i)).join('')}`

const [north, south] = [starts[CROSSING_STAGE], starts[CROSSING_STAGE + 1]]

/** The middle of the bridge: halfway between the starts of stages 14 and 15. */
export const crossing: Point = { x: (north.x + south.x) / 2, y: (north.y + south.y) / 2 }

/** A point on the stage's line across the bridge, by how far east of the middle it is. */
export const onCrossing = (east: number): Point => ({
  x: crossing.x + east,
  y: crossing.y + (east * (north.y - south.y)) / (north.x - south.x),
})
