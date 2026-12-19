import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { setFavouriteTeam } from '../lib/favourite'
import { PrivacyPage } from './PrivacyPage'

describe('PrivacyPage', () => {
  it('lists the cookies the site sets', () => {
    render(<PrivacyPage />, { wrapper: MemoryRouter })
    expect(screen.getByRole('heading', { name: 'Privacy and cookies' })).toBeInTheDocument()
    for (const name of ['greenbelt.auth', 'greenbelt.sign-in-step', 'greenbelt.trusted-device']) {
      expect(screen.getByText(name, { selector: 'code' })).toBeInTheDocument()
    }
  })

  it('removes the followed team and saved results from the device', async () => {
    setFavouriteTeam({ id: 3, name: 'Canal Path AC', eventId: 1 })
    localStorage.setItem('gbr:results-cache', '{}')
    localStorage.setItem('gbr:install-offer-hidden', 'true')
    vi.spyOn(window, 'alert').mockImplementation(() => {})
    render(<PrivacyPage />, { wrapper: MemoryRouter })

    await userEvent.click(screen.getByRole('button', { name: 'Remove these from this device' }))

    expect(localStorage.getItem('gbr:favourite-team')).toBeNull()
    expect(localStorage.getItem('gbr:results-cache')).toBeNull()
    expect(localStorage.getItem('gbr:install-offer-hidden')).toBeNull()
  })
})
