import { describe, expect, it } from 'vitest'
import { crossing, finishPoint, onCrossing, ROUTE_STAGES, routeStarts, stagePaths, wholeRoute } from './route'

describe('the route map', () => {
  it('has a start and a piece of line for all 22 stages', () => {
    expect(ROUTE_STAGES).toBe(22)
    expect(routeStarts).toHaveLength(22)
    expect(stagePaths).toHaveLength(22)
  })

  it('joins each stage to the start of the next, and the last to the finish', () => {
    const ends = [...routeStarts.slice(1), finishPoint]
    stagePaths.forEach((path, i) => {
      expect(path.startsWith(`M${routeStarts[i].x.toFixed(1)} ${routeStarts[i].y.toFixed(1)}`)).toBe(true)
      expect(path.endsWith(`${ends[i].x.toFixed(1)} ${ends[i].y.toFixed(1)}`)).toBe(true)
    })
    expect(`${wholeRoute}${stagePaths.join('')}`).not.toContain('NaN')
  })

  it('takes stage 14 straight along the bridge', () => {
    const [north, south] = [routeStarts[13], routeStarts[14]]
    expect(stagePaths[13]).toMatch(/^M[\d.]+ [\d.]+L[\d.]+ [\d.]+$/)
    expect(onCrossing(north.x - crossing.x).y).toBeCloseTo(north.y)
    expect(onCrossing(south.x - crossing.x).y).toBeCloseTo(south.y)
  })
})
