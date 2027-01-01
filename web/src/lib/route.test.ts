import { describe, expect, it } from 'vitest'
import { crossing, crossingEnd, finishPoint, onCrossing, ROUTE_STAGES, routeStarts, stagePaths, transferPath, wholeRoute } from './route'

describe('the route map', () => {
  it('has a start and a piece of line for all 22 stages', () => {
    expect(ROUTE_STAGES).toBe(22)
    expect(routeStarts).toHaveLength(22)
    expect(stagePaths).toHaveLength(22)
  })

  it('joins each stage to the start of the next, stage 14 to Davy Down and the last to the finish', () => {
    const ends: { x: number; y: number }[] = [...routeStarts.slice(1), finishPoint]
    ends[13] = crossingEnd
    stagePaths.forEach((path, i) => {
      expect(path.startsWith(`M${routeStarts[i].x.toFixed(1)} ${routeStarts[i].y.toFixed(1)}`)).toBe(true)
      expect(path.endsWith(`${ends[i].x.toFixed(1)} ${ends[i].y.toFixed(1)}`)).toBe(true)
    })
    expect(`${wholeRoute}${stagePaths.join('')}`).not.toContain('NaN')
  })

  it('keeps the bridge, from Davy Down to the start of stage 15, apart from the stages', () => {
    const stoneLodge = routeStarts[14]
    expect(transferPath).toBe(`M${crossingEnd.x.toFixed(1)} ${crossingEnd.y.toFixed(1)}L${stoneLodge.x.toFixed(1)} ${stoneLodge.y.toFixed(1)}`)
    expect(stagePaths).not.toContain(transferPath)
    expect(onCrossing(crossingEnd.x - crossing.x).y).toBeCloseTo(crossingEnd.y)
    expect(onCrossing(stoneLodge.x - crossing.x).y).toBeCloseTo(stoneLodge.y)
  })
})
