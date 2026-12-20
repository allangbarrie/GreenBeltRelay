import { Link } from 'react-router'
import { setFavouriteTeam } from '../lib/favourite'
import { resetInstallOffer } from '../pwa'

/**
 * What the site stores on visitors' devices and what personal details it holds, in plain words.
 * Everything stored is needed for something the visitor uses or asked for, so no consent banner is needed
 * (UK PECR "strictly necessary" exemption), but visitors should still be told. Keep this page in step with the
 * code: api/Auth (cookies), web/src/lib/favourite.ts and web/src/api/persist.ts (browser storage), public/sw.js.
 */
export function PrivacyPage() {
  const forget = () => {
    setFavouriteTeam(null)
    resetInstallOffer()
    try {
      localStorage.removeItem('gbr:results-cache')
    } catch {
      // storage blocked: nothing was saved anyway
    }
    window.alert('Done. The team you followed, the saved results and your choices have been removed from this device.')
  }

  return (
    <div className="prose">
      <h1>Privacy and cookies</h1>
      <p className="lede">What this site stores on your device, and what it knows about you.</p>

      <h2>In short</h2>
      <ul>
        <li>No advertising, no tracking across other sites, and no analytics services such as Google Analytics.</li>
        <li>Spectators don't need an account, and the site sets no cookies for them.</li>
        <li>
          Everything stored on your device is there to make a part of the site work for you, so the site doesn't ask
          for your consent first. This page explains each item.
        </li>
      </ul>

      <h2>Cookies</h2>
      <p>Only team captains and race organisers who sign in get cookies:</p>
      <ul className="cookie-list">
        <li>
          <code>greenbelt.auth</code>
          <span>Keeps you signed in. Lasts until you sign out, or 8 hours without using the site.</span>
        </li>
        <li>
          <code>greenbelt.sign-in-step</code>
          <span>Organisers only: remembers whose password was right while they enter the emailed code. Lasts 15 minutes.</span>
        </li>
        <li>
          <code>greenbelt.trusted-device</code>
          <span>
            Organisers only, and only if they tick "Don't ask for a code on this device": skips the emailed code on this
            device. Lasts 30 days.
          </span>
        </li>
      </ul>
      <p className="small muted">
        These cookies can't be read by the site's scripts or sent from other sites, and in the live site they only
        travel over a secure connection.
      </p>

      <h2>Saved in your browser</h2>
      <ul>
        <li>
          <strong>The team you follow</strong>, if you press Follow on a team's page, so it shows first on this device.
          It isn't sent to us.
        </li>
        <li>
          <strong>The last results you looked at</strong>, for up to 7 days, so the pages still open when the signal
          drops at a finish. Only public results are saved, never anything from signed-in pages.
        </li>
        <li>
          <strong>"Don't show again"</strong>, if you close the offer to add the site to your home screen with it.
        </li>
        <li>
          <strong>The site's own files</strong> (pages, fonts and logos), so it opens without signal and loads quickly.
        </li>
      </ul>
      <p>
        <button type="button" className="button button--quiet button--small" onClick={forget}>
          Remove these from this device
        </button>{' '}
        <span className="small muted">(or clear this site's data in your browser's settings)</span>
      </p>

      <h2>Counting visitors</h2>
      <p>
        To know how many people follow the race, the site counts visits to its pages (not organisers') without
        cookies. Each
        visit is turned into a scrambled code from your connection's address and browser type, mixed with a random
        value that changes every day. The code can't be turned back into your address, the codes are never saved, and
        the same person can't be recognised from one day to the next. Only the day's totals are kept.
      </p>

      <h2>Personal details the site holds</h2>
      <ul>
        <li>
          <strong>Runners:</strong> name, age and sex category (for example "V45 Women"), race number, early starts,
          and stage times. Results, including names, are public on this site, as at any race. Course records, which name
          the record holder, are seen only by the organisers.
        </li>
        <li>
          <strong>Team captains and organisers:</strong> email address, and a password stored only in scrambled
          (hashed) form that nobody can read. Email addresses are used only for invites, password resets and sign-in
          codes. A correction a captain sends to a result is kept with their email address, and the organiser&apos;s
          who checked it.
        </li>
        <li>
          <strong>Security:</strong> to slow down password guessing, the site briefly keeps count of sign-in attempts
          from each connection's address (for a minute) and of wrong passwords on each account.
        </li>
      </ul>
      <p>
        The site runs on Microsoft Azure in the UK, which also sends the site's emails. Nothing is sold or shared with
        anyone else.
      </p>

      <h2>Corrections and questions</h2>
      <p>
        If a result or your details are wrong, or you'd like your name removed from the results, ask your team captain
        or contact the race organisers.
      </p>

      <p className="small">
        <Link to="/">Back to the results</Link>
      </p>
    </div>
  )
}
