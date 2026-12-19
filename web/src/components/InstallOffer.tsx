import { useState } from 'react'
import { hideInstallOffer, installOfferHidden, promptInstall, useInstallOption } from '../pwa'

/**
 * "Add to your home screen": a button where the browser can install, the steps on iPhone, nothing once installed.
 * Visitors can close it for now, or for good ("Don't show again", remembered in this browser).
 */
export function InstallOffer() {
  const option = useInstallOption()
  const [hidden, setHidden] = useState(installOfferHidden)
  if (!option || hidden) return null

  const close = (forGood: boolean) => {
    hideInstallOffer(forGood)
    setHidden(true)
  }

  return (
    <aside className="install" aria-labelledby="install-heading">
      <img src="/brand/icon-192.png" alt="" width={48} height={48} className="install__icon" />
      <div>
        <h2 id="install-heading">Keep the results on your phone</h2>
        {option === 'prompt' ? (
          <p>
            Add the Green Belt Relay to your home screen: it opens like an app, and shows the last results even without
            signal.{' '}
            <button type="button" className="button button--small" onClick={() => void promptInstall()}>
              Install
            </button>
          </p>
        ) : (
          <p>
            Tap <strong>Share</strong> then <strong>Add to Home Screen</strong>: it opens like an app, and shows the
            last results even without signal.
          </p>
        )}
        <p className="install__dismiss small">
          <button type="button" className="link-button" onClick={() => close(true)}>
            Don't show again
          </button>
        </p>
      </div>
      <button type="button" className="install__close" onClick={() => close(false)} aria-label="Not now">
        <span aria-hidden="true">×</span>
      </button>
    </aside>
  )
}

