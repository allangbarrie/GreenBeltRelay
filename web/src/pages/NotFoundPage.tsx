import { isRouteErrorResponse, Link, useRouteError } from 'react-router'

export function NotFoundPage() {
  return (
    <>
      <h1>Page not found</h1>
      <p>
        That page doesn't exist. <Link to="/">Go to the results</Link>.
      </p>
    </>
  )
}

/** Shown if a page crashes while rendering, instead of a blank screen. */
export function RouteErrorPage() {
  const error = useRouteError()
  if (isRouteErrorResponse(error) && error.status === 404) return <NotFoundPage />
  return (
    <div className="content">
      <h1>Something went wrong</h1>
      <p>
        Please reload the page. If it keeps happening, let the race organisers know. <Link to="/">Back to the results</Link>
      </p>
    </div>
  )
}
