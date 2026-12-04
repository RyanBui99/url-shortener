import { z } from 'zod'

/** RFC 9457 ProblemDetails, as the API returns it. `errors` exists only on validation problems. */
const problemDetailsSchema = z.object({
  status: z.number(),
  title: z.string().optional(),
  detail: z.string().optional(),
  errors: z.record(z.string(), z.array(z.string())).optional(),
})

export type ProblemDetails = z.infer<typeof problemDetailsSchema>

/** Returns the ProblemDetails in a response body, or null when the body is not one. */
export function parseProblemDetails(responseBody: unknown): ProblemDetails | null {
  const parsedProblem = problemDetailsSchema.safeParse(responseBody)
  return parsedProblem.success ? parsedProblem.data : null
}
