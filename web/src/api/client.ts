import createClient from 'openapi-fetch'
import type { components, paths } from './schema'

/**
 * Typed HTTP client for the Green Belt API.
 *
 * `paths` is generated from the API's OpenAPI document (`npm run gen:api`), so every URL, parameter,
 * request body and response here is checked by TypeScript. If the API changes shape, `npm run typecheck`
 * points at every line of the React app that needs updating.
 *
 * baseUrl is empty: requests go to the same origin as the page (/api/...). In development Vite forwards
 * them to the API; the browser sends the sign-in cookie automatically because it's the same origin.
 */
export const api = createClient<paths>({ baseUrl: '' })

/** Shorthand for the API's data shapes, e.g. `Schema<'TeamSummaryDto'>`. */
export type Schema<Name extends keyof components['schemas']> = components['schemas'][Name]

/** The RFC 9457 "problem details" body the API returns for every error. */
export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  /** Present on 400 validation errors: field name -> messages. */
  errors?: Record<string, string[]>
}

/** Thrown for any non-success response, so components and TanStack Query can treat errors uniformly. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(status: number, problem: ProblemDetails | undefined) {
    super(problem?.detail ?? problem?.title ?? `Request failed (${status})`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem ?? {}
  }
}

/**
 * openapi-fetch returns `{ data, error, response }` instead of throwing. TanStack Query expects a
 * query function to throw on failure, so this converts one style to the other.
 */
export async function unwrap<T>(request: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
  const { data, error, response } = await request
  if (!response.ok) {
    throw new ApiError(response.status, isProblem(error) ? error : undefined)
  }
  return data as T
}

function isProblem(value: unknown): value is ProblemDetails {
  return typeof value === 'object' && value !== null
}
