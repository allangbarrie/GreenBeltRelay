import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { listenForInstallPrompt, resetInstallOffer } from '../pwa'
import { InstallOffer } from './InstallOffer'

listenForInstallPrompt()

const userAgent = navigator.userAgent
afterEach(() => {
  Object.defineProperty(navigator, 'userAgent', { value: userAgent, configurable: true })
  resetInstallOffer()
})

const onIphone = () =>
  Object.defineProperty(navigator, 'userAgent', { value: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', configurable: true })

/** What Chrome sends when the site can be installed. */
function offerInstall() {
  const event = Object.assign(new Event('beforeinstallprompt', { cancelable: true }), {
    prompt: vi.fn(() => Promise.resolve()),
    userChoice: Promise.resolve({ outcome: 'accepted' }),
  })
  act(() => void window.dispatchEvent(event))
  return event
}

describe('InstallOffer', () => {
  it('shows nothing where the site can’t be installed', () => {
    render(<InstallOffer />)
    expect(screen.queryByRole('complementary')).not.toBeInTheDocument()
  })

  it('opens the browser’s install dialog when offered', async () => {
    render(<InstallOffer />)
    const event = offerInstall()
    expect(event.defaultPrevented).toBe(true) // no browser mini-bar

    await userEvent.click(screen.getByRole('button', { name: 'Install' }))
    expect(event.prompt).toHaveBeenCalled()
    expect(screen.queryByRole('button', { name: 'Install' })).not.toBeInTheDocument() // an offer works once
  })

  it('explains the steps on an iPhone, which has no install dialog', () => {
    Object.defineProperty(navigator, 'userAgent', { value: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', configurable: true })
    render(<InstallOffer />)
    expect(screen.getByRole('complementary')).toHaveTextContent('Tap Share then Add to Home Screen')
  })

  it('closes for now with ×, and comes back on the next visit', async () => {
    onIphone()
    const { unmount } = render(<InstallOffer />)
    await userEvent.click(screen.getByRole('button', { name: 'Not now' }))
    expect(screen.queryByRole('complementary')).not.toBeInTheDocument()
    expect(localStorage.getItem('gbr:install-offer-hidden')).toBeNull()

    // Back on the home page in the same visit: still closed.
    unmount()
    render(<InstallOffer />)
    expect(screen.queryByRole('complementary')).not.toBeInTheDocument()
  })

  it('stays away for good with "Don\'t show again"', async () => {
    onIphone()
    render(<InstallOffer />)
    await userEvent.click(screen.getByRole('button', { name: "Don't show again" }))
    expect(screen.queryByRole('complementary')).not.toBeInTheDocument()
    expect(localStorage.getItem('gbr:install-offer-hidden')).toBe('true')
  })
})
