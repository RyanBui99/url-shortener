import { z } from 'zod'
import { parseProblemDetails } from './problemDetails'

const linksPath = '/api/links'

/** One link, as `POST /api/links` returns it. `createdAt` is ISO 8601 in UTC. */
const linkResponseSchema = z.object({
  code: z.string(),
  shortUrl: z.string(),
  url: z.string(),
  createdAt: z.string(),
})

export type LinkResponse = z.infer<typeof linkResponseSchema>

export type CreateLinkField = 'url'

export type CreateLinkResult =
  | { status: 'created'; link: LinkResponse }
  | { status: 'invalid'; fieldErrors: Partial<Record<CreateLinkField, string>> }
  | { status: 'failed' }

/** Reads a JSON body. A body that is not JSON (an HTML error page from a proxy) reads as null. */
async function readJsonBody(response: Response): Promise<unknown> {
  try {
    return await response.json()
  } catch {
    return null
  }
}

/** Creates a link. A network error, a 5xx or an unexpected body all become `failed`. */
export async function createLink(longUrl: string): Promise<CreateLinkResult> {
  let response: Response
  try {
    response = await fetch(linksPath, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ url: longUrl }),
    })
  } catch (networkError) {
    console.error('Create link request failed', networkError)
    return { status: 'failed' }
  }

  const responseBody = await readJsonBody(response)

  const parsedLink = linkResponseSchema.safeParse(responseBody)
  if (response.status === 201 && parsedLink.success) {
    return { status: 'created', link: parsedLink.data }
  }

  const urlError = parseProblemDetails(responseBody)?.errors?.url?.[0]
  if (response.status === 400 && urlError !== undefined) {
    return { status: 'invalid', fieldErrors: { url: urlError } }
  }

  console.error('Create link returned an unexpected response', response.status, responseBody)
  return { status: 'failed' }
}
