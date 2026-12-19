import { promptInstall, useInstallOption } from '../pwa'

/** "Add to your home screen": a button where the browser can install, the steps on iPhone, nothing once installed. */
export function InstallOffer() {
  const option = useInstallOption()
  if (!option) return null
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
            Tap <strong>Share</strong> then <strong>Add to Home Screen</strong>: it opens
            like an app, and shows the last results even without signal.
          </p>
        )}
      </div>
    </aside>
  )
}
