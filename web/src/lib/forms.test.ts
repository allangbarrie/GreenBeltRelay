import { describe, expect, it } from 'vitest'
import { ApiError } from '../api/client'
import { fieldErrors, formError } from './forms'

const validation = new ApiError(400, {
  title: 'One or more validation errors occurred.',
  errors: { FirstName: ['The FirstName field is required.'], BibId: ['That bib is taken.', 'Another.'] },
})

describe('fieldErrors', () => {
  it('maps the API’s PascalCase fields to camelCase form fields', () => {
    expect(fieldErrors(validation)).toEqual({
      firstName: 'The FirstName field is required.',
      bibId: 'That bib is taken. Another.',
    })
  })

  it('is empty for other errors', () => {
    expect(fieldErrors(new ApiError(409, { detail: 'Clash' }))).toEqual({})
    expect(fieldErrors(new Error('network'))).toEqual({})
  })
})

describe('formError', () => {
  it('points at the fields when there are field errors', () => {
    expect(formError(validation)).toBe('Please correct the highlighted fields.')
  })

  it('shows the API’s explanation for a conflict', () => {
    expect(formError(new ApiError(409, { detail: 'Bib 510 is already issued to another team.' }))).toBe(
      'Bib 510 is already issued to another team.',
    )
  })

  it('is null when there is no error', () => {
    expect(formError(null)).toBeNull()
  })
})
