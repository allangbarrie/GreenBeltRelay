import { ApiError } from '../api/client'
import { describeError } from './errors'

/**
 * Field-level messages from a 400 ValidationProblem, keyed by camelCase field name so they match the
 * form's own field names: { firstName: "The FirstName field is required." }.
 * The API reports field names in PascalCase ("FirstName"), as ASP.NET's validation does.
 */
export function fieldErrors(error: unknown): Record<string, string> {
  if (!(error instanceof ApiError) || !error.problem.errors) return {}
  return Object.fromEntries(
    Object.entries(error.problem.errors).map(([field, messages]) => [
      field.charAt(0).toLowerCase() + field.slice(1),
      messages.join(' '),
    ]),
  )
}

/**
 * The message to show above a form: nothing when every problem is attached to a field,
 * otherwise the API's explanation (e.g. a 409 "Bib 510 is already issued to another team.").
 */
export function formError(error: unknown): string | null {
  if (!error) return null
  if (Object.keys(fieldErrors(error)).length > 0) return 'Please correct the highlighted fields.'
  if (error instanceof ApiError && error.status === 409 && error.problem.detail) return error.problem.detail
  return describeError(error)
}
