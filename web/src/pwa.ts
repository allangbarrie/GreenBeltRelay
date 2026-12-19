import { useSyncExternalStore } from 'react'

// Two things that make the site behave like an app on a phone:
//  - the service worker (public/sw.js), which keeps the app's own files so it opens with no signal;
//  - the install prompt, so it can be added to the home screen and open full screen like an app.

/** Registers the service worker. Production only: in development Vite serves fresh files on every change. */
export function registerServiceWorker() {
  if (!import.meta.env.PROD || !('serviceWorker' in navigator)) return
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch(() => {
      // Not fatal: the site just won't work offline.
    })
  })
}

/** Chrome, Edge and Android's event offering to install the site. Not in TypeScript's DOM types yet. */
interface BeforeInstallPromptEvent extends Event {
  prompt(): Promise<void>
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>
}

let deferred: BeforeInstallPromptEvent | null = null
const listeners = new Set<() => void>()
const notify = () => listeners.forEach((l) => l())

/**
 * The browser offers installing once, early, often before React has drawn anything, so the offer is caught here
 * at startup and kept until the visitor presses "Install".
 */
export function listenForInstallPrompt() {
  window.addEventListener('beforeinstallprompt', (event) => {
    event.preventDefault() // no browser mini-bar: the home page offers it instead
    deferred = event as BeforeInstallPromptEvent
    notify()
  })
  window.addEventListener('appinstalled', () => {
    deferred = null
    notify()
  })
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/** Shows the browser's install dialog. */
export async function promptInstall() {
  if (!deferred) return
  const event = deferred
  deferred = null // each offer can be used once
  notify()
  await event.prompt()
}

export type InstallOption = 'prompt' | 'ios' | null

/**
 * How this visitor can install the site: 'prompt' (the browser can show its install dialog), 'ios' (iPhone and
 * iPad have no dialog: Share, then Add to Home Screen), or null (already installed, or not possible here).
 */
export function useInstallOption(): InstallOption {
  const canPrompt = useSyncExternalStore(subscribe, () => deferred !== null, () => false)
  if (isInstalled()) return null
  if (canPrompt) return 'prompt'
  return isIos() ? 'ios' : null
}

function isInstalled() {
  return window.matchMedia?.('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true
}

function isIos() {
  // iPadOS reports itself as a Mac, but with a touch screen.
  return /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.userAgent.includes('Macintosh') && navigator.maxTouchPoints > 1)
}
