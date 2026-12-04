import { z } from 'zod'
import { parseProblemDetails } from './problemDetails'

const linksPath = '/api/links'

/** One link, as `POST /api/links` returns it and as each `GET /api/links` item. `createdAt` is ISO 8601 in UTC. */
const linkResponseSchema = z.object({
  code: z.string(),
  shortUrl: z.string(),
  url: z.string(),
  createdAt: z.iso.datetime(),
})

export type LinkResponse = z.infer<typeof linkResponseSchema>

const linkListSchema = z.array(linkResponseSchema)

/** The `POST /api/links` body. A blank `customCode` makes the server generate a code. */
const createLinkRequestSchema = z.object({
  url: z.string(),
  customCode: z.string(),
})

export type CreateLinkRequest = z.infer<typeof createLinkRequestSchema>

export type CreateLinkField = keyof CreateLinkRequest

export type CreateLinkResult =
  | { status: 'created'; link: LinkResponse }
  | { status: 'invalid'; fieldErrors: Partial<Record<CreateLinkField, string>> }
  | { status: 'failed' }

export type ListLinksResult = { status: 'loaded'; links: LinkResponse[] } | { status: 'failed' }

/** Reads a JSON body. A body that is not JSON (an HTML error page from a proxy) reads as null. */
async function readJsonBody(response: Response): Promise<unknown> {
  try {
    return await response.json()
  } catch {
    return null
  }
}

/** Creates a link. A network error, a 5xx or an unexpected body all become `failed`. */
export async function createLink(createLinkRequest: CreateLinkRequest): Promise<CreateLinkResult> {
  let response: Response
  try {
    response = await fetch(linksPath, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(createLinkRequest),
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

  // 400 is a field that breaks a rule. 409 is a custom code that is already taken.
  const serverFieldErrors = parseProblemDetails(responseBody)?.errors
  const urlError = serverFieldErrors?.url?.[0]
  const customCodeError = serverFieldErrors?.customCode?.[0]
  if ((response.status === 400 || response.status === 409) && (urlError !== undefined || customCodeError !== undefined)) {
    return {
      status: 'invalid',
      fieldErrors: {
        ...(urlError !== undefined && { url: urlError }),
        ...(customCodeError !== undefined && { customCode: customCodeError }),
      },
    }
  }

  console.error('Create link returned an unexpected response', response.status, responseBody)
  return { status: 'failed' }
}

/** Lists every link, newest first. A network error, a non-200 or an unexpected body all become `failed`. */
export async function listLinks(): Promise<ListLinksResult> {
  let response: Response
  try {
    response = await fetch(linksPath)
  } catch (networkError) {
    console.error('List links request failed', networkError)
    return { status: 'failed' }
  }

  const responseBody = await readJsonBody(response)

  const parsedLinks = linkListSchema.safeParse(responseBody)
  if (response.status === 200 && parsedLinks.success) {
    return { status: 'loaded', links: parsedLinks.data }
  }

  console.error('List links returned an unexpected response', response.status, responseBody)
  return { status: 'failed' }
}
