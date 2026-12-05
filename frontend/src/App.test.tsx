import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import App from './App'

const newerLink = {
  code: 'mhrp9d0s',
  shortUrl: 'http://localhost:5185/mhrp9d0s',
  url: 'https://example.com/newer',
  createdAt: '2026-12-04T21:26:17.251451Z',
}

const olderLink = {
  code: '2r0z0c4f',
  shortUrl: 'http://localhost:5185/2r0z0c4f',
  url: 'https://example.com/older',
  createdAt: '2026-12-04T21:26:17.196375Z',
}

const fetchMock = vi.fn<typeof fetch>()

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  vi.unstubAllGlobals()
  fetchMock.mockReset()
})

function buildJsonResponse(responseBody: unknown, status: number, contentType = 'application/json'): Response {
  return new Response(JSON.stringify(responseBody), { status, headers: { 'Content-Type': contentType } })
}

function readShortLinksInRowOrder(historyTable: HTMLElement): string[] {
  const [, ...linkRows] = within(historyTable).getAllByRole('row')
  return linkRows.map((linkRow) => within(linkRow).getByRole('link').textContent ?? '')
}

test('AC-S3-3: shows a loading state while the history loads', async () => {
  fetchMock.mockReturnValue(new Promise<Response>(() => {}))
  render(<App />)

  expect(await screen.findByText('Loading your links…')).not.toBeNull()
  const [requestPath, requestInit] = fetchMock.mock.calls[0]
  expect(requestPath).toBe('/api/links')
  expect(requestInit?.method ?? 'GET').toBe('GET')
})

test('AC-S3-3: shows an empty state when there are no links', async () => {
  fetchMock.mockResolvedValue(buildJsonResponse([], 200))
  render(<App />)

  expect(await screen.findByText('No links yet. Links you shorten appear here.')).not.toBeNull()
  expect(screen.queryByText('Loading your links…')).toBeNull()
})

test.each([
  ['a network error', () => fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))],
  ['a 500 ProblemDetails', () => fetchMock.mockResolvedValue(buildJsonResponse({ status: 500, title: 'An error occurred' }, 500, 'application/problem+json'))],
  ['a link with a createdAt that is not a date', () => fetchMock.mockResolvedValue(buildJsonResponse([{ ...olderLink, createdAt: '' }], 200))],
])('AC-S3-3: %s shows one error message', async (_failureName, arrangeFailure) => {
  arrangeFailure()
  render(<App />)

  const historyErrors = await screen.findAllByRole('alert')
  expect(historyErrors).toHaveLength(1)
  expect(historyErrors[0].textContent).toBe('Could not load your links. Reload the page to try again.')
})

test('AC-S3-3: shows the links in the order the server returns them', async () => {
  fetchMock.mockResolvedValue(buildJsonResponse([newerLink, olderLink], 200))
  render(<App />)

  const historyTable = await screen.findByRole('table', { name: 'Your links' })
  expect(readShortLinksInRowOrder(historyTable)).toEqual([newerLink.shortUrl, olderLink.shortUrl])
  expect(within(historyTable).getByText(newerLink.url)).not.toBeNull()
})

const createdLink = {
  code: 'n3wl1nk0',
  shortUrl: 'http://localhost:5185/n3wl1nk0',
  url: 'https://example.com/created',
  createdAt: '2026-12-04T22:00:00.000000Z',
}

function arrangeHistoryThenCreate(historyLinks: unknown[]) {
  fetchMock.mockImplementation((_requestPath, requestInit) =>
    Promise.resolve(
      requestInit?.method === 'POST' ? buildJsonResponse(createdLink, 201) : buildJsonResponse(historyLinks, 200),
    ),
  )
}

function submitUrl(longUrl: string) {
  fireEvent.change(screen.getByLabelText('Long URL'), { target: { value: longUrl } })
  fireEvent.click(screen.getByRole('button', { name: /shorten/i }))
}

test('AC-S3-4: after a create, the new link appears at the top of the history', async () => {
  arrangeHistoryThenCreate([olderLink])
  render(<App />)
  const historyTable = await screen.findByRole('table', { name: 'Your links' })

  submitUrl(createdLink.url)

  await waitFor(() => expect(readShortLinksInRowOrder(historyTable)).toEqual([createdLink.shortUrl, olderLink.shortUrl]))
})
