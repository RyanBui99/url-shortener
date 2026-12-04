import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { CreateLinkForm } from './CreateLinkForm'

const createdLinkBody = {
  code: 'r9if617l',
  shortUrl: 'http://localhost:5185/r9if617l',
  url: 'https://example.com/a/long/path',
  createdAt: '2026-12-04T17:18:25.303Z',
}

const fetchMock = vi.fn<typeof fetch>()
const onLinkCreatedMock = vi.fn()

beforeEach(() => {
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  vi.unstubAllGlobals()
  fetchMock.mockReset()
  onLinkCreatedMock.mockReset()
})

function jsonResponse(responseBody: unknown, status: number, contentType = 'application/json'): Response {
  return new Response(JSON.stringify(responseBody), { status, headers: { 'Content-Type': contentType } })
}

function submitUrl(longUrl: string) {
  fireEvent.change(screen.getByLabelText('Long URL'), { target: { value: longUrl } })
  fireEvent.click(screen.getByRole('button', { name: /shorten/i }))
}

test('AC-S1-6: shows the short URL after a successful create', async () => {
  fetchMock.mockResolvedValue(jsonResponse(createdLinkBody, 201))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('https://example.com/a/long/path')

  const shortLink = await screen.findByRole('link', { name: createdLinkBody.shortUrl })
  expect(shortLink.getAttribute('href')).toBe(createdLinkBody.shortUrl)
  const [requestPath, requestInit] = fetchMock.mock.calls[0]
  expect(requestPath).toBe('/api/links')
  expect(requestInit?.method).toBe('POST')
  expect(requestInit?.body).toBe(JSON.stringify({ url: 'https://example.com/a/long/path' }))
  expect(onLinkCreatedMock).toHaveBeenCalledExactlyOnceWith(createdLinkBody)
  expect(screen.getByLabelText('Long URL')).toHaveProperty('value', '')
})

test('AC-S1-6: disables the submit button while a create runs', async () => {
  let resolveCreate: (response: Response) => void = () => {}
  fetchMock.mockReturnValue(new Promise<Response>((resolve) => (resolveCreate = resolve)))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('https://example.com/a/long/path')

  const submitButton = screen.getByRole('button', { name: /shorten/i })
  expect(submitButton).toHaveProperty('disabled', true)
  resolveCreate(jsonResponse(createdLinkBody, 201))
  await waitFor(() => expect(submitButton).toHaveProperty('disabled', false))
})

test('AC-S1-6: a URL typed while a create runs is kept after the create succeeds', async () => {
  let resolveCreate: (response: Response) => void = () => {}
  fetchMock.mockReturnValue(new Promise<Response>((resolve) => (resolveCreate = resolve)))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('https://example.com/a/long/path')
  fireEvent.change(screen.getByLabelText('Long URL'), { target: { value: 'https://example.com/typed-meanwhile' } })
  resolveCreate(jsonResponse(createdLinkBody, 201))

  await waitFor(() => expect(onLinkCreatedMock).toHaveBeenCalledOnce())
  expect(screen.getByLabelText('Long URL')).toHaveProperty('value', 'https://example.com/typed-meanwhile')
})

test('AC-S1-7: shows a server error on url under the URL input', async () => {
  const urlErrorMessage = 'Enter a full URL that starts with http:// or https://.'
  fetchMock.mockResolvedValue(
    jsonResponse({ status: 400, title: 'One or more validation errors occurred.', errors: { url: [urlErrorMessage] } }, 400, 'application/problem+json'),
  )
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('ftp://example.com/file')

  const urlError = await screen.findByText(urlErrorMessage)
  const urlInput = screen.getByLabelText('Long URL')
  expect(urlInput.getAttribute('aria-invalid')).toBe('true')
  expect(urlInput.getAttribute('aria-describedby')).toBe(urlError.id)
  expect(screen.queryByRole('alert')).toBeNull()
})

test.each([
  ['a network error', () => fetchMock.mockRejectedValue(new TypeError('Failed to fetch'))],
  ['a 500 ProblemDetails', () => fetchMock.mockResolvedValue(jsonResponse({ status: 500, title: 'An error occurred' }, 500, 'application/problem+json'))],
  ['a 502 HTML page from the proxy', () => fetchMock.mockResolvedValue(new Response('<html>Bad gateway</html>', { status: 502, headers: { 'Content-Type': 'text/html' } }))],
])('AC-S1-7: %s shows one message on the form and keeps the input value', async (_failureName, arrangeFailure) => {
  arrangeFailure()
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('https://example.com/kept-value')

  const formMessages = await screen.findAllByRole('alert')
  expect(formMessages).toHaveLength(1)
  expect(screen.getByLabelText('Long URL')).toHaveProperty('value', 'https://example.com/kept-value')
  expect(screen.getByRole('button', { name: /shorten/i })).toHaveProperty('disabled', false)
})
