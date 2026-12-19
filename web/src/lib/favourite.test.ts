import { act, renderHook } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { setFavouriteTeam, useFavouriteTeam } from './favourite'

afterEach(() => setFavouriteTeam(null))

describe('useFavouriteTeam', () => {
  it('remembers the followed team in the browser and updates when it changes', () => {
    const { result } = renderHook(() => useFavouriteTeam(1))
    expect(result.current).toBeNull()

    act(() => setFavouriteTeam({ id: 7, name: 'Riverside Runners', eventId: 1 }))
    expect(result.current).toEqual({ id: 7, name: 'Riverside Runners', eventId: 1 })
    expect(JSON.parse(localStorage.getItem('gbr:favourite-team')!)).toMatchObject({ id: 7 })

    act(() => setFavouriteTeam(null))
    expect(result.current).toBeNull()
  })

  it('ignores a team followed in an earlier year’s event', () => {
    setFavouriteTeam({ id: 7, name: 'Riverside Runners', eventId: 1 })
    expect(renderHook(() => useFavouriteTeam(2)).result.current).toBeNull()
  })

  it('ignores anything in storage that isn’t a team', () => {
    localStorage.setItem('gbr:favourite-team', '{not json')
    expect(renderHook(() => useFavouriteTeam()).result.current).toBeNull()
  })
})
