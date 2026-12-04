// Hand-written guard instead of a schema library: the user chose to skip zod for now.

/** RFC 9457 ProblemDetails, as the API returns it. `errors` exists only on validation problems. */
export type ProblemDetails = {
  status?: number
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

function isRecord(candidate: unknown): candidate is Record<string, unknown> {
  return typeof candidate === 'object' && candidate !== null && !Array.isArray(candidate)
}

function isStringArray(candidate: unknown): candidate is string[] {
  return Array.isArray(candidate) && candidate.every((entry) => typeof entry === 'string')
}

/** Returns the ProblemDetails in a response body, or null when the body is not one. */
export function parseProblemDetails(responseBody: unknown): ProblemDetails | null {
  if (!isRecord(responseBody) || typeof responseBody.status !== 'number') {
    return null
  }

  const fieldErrors: Record<string, string[]> = {}
  if (isRecord(responseBody.errors)) {
    for (const [fieldName, fieldMessages] of Object.entries(responseBody.errors)) {
      if (isStringArray(fieldMessages)) {
        fieldErrors[fieldName] = fieldMessages
      }
    }
  }

  return {
    status: responseBody.status,
    title: typeof responseBody.title === 'string' ? responseBody.title : undefined,
    detail: typeof responseBody.detail === 'string' ? responseBody.detail : undefined,
    errors: Object.keys(fieldErrors).length > 0 ? fieldErrors : undefined,
  }
}
