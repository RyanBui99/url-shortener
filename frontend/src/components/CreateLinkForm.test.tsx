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

function buildJsonResponse(responseBody: unknown, status: number, contentType = 'application/json'): Response {
  return new Response(JSON.stringify(responseBody), { status, headers: { 'Content-Type': contentType } })
}

function submitUrl(longUrl: string) {
  fireEvent.change(screen.getByLabelText('Long URL'), { target: { value: longUrl } })
  fireEvent.click(screen.getByRole('button', { name: /shorten/i }))
}

test('AC-S1-6: shows the short URL after a successful create', async () => {
  fetchMock.mockResolvedValue(buildJsonResponse(createdLinkBody, 201))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('https://example.com/a/long/path')

  const shortLink = await screen.findByRole('link', { name: createdLinkBody.shortUrl })
  expect(shortLink.getAttribute('href')).toBe(createdLinkBody.shortUrl)
  const [requestPath, requestInit] = fetchMock.mock.calls[0]
  expect(requestPath).toBe('/api/links')
  expect(requestInit?.method).toBe('POST')
  expect(requestInit?.body).toBe(JSON.stringify({ url: 'https://example.com/a/long/path', customCode: '' }))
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
  resolveCreate(buildJsonResponse(createdLinkBody, 201))
  await waitFor(() => expect(submitButton).toHaveProperty('disabled', false))
})

test('AC-S1-6: a URL typed while a create runs is kept after the create succeeds', async () => {
  let resolveCreate: (response: Response) => void = () => {}
  fetchMock.mockReturnValue(new Promise<Response>((resolve) => (resolveCreate = resolve)))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  submitUrl('https://example.com/a/long/path')
  fireEvent.change(screen.getByLabelText('Long URL'), { target: { value: 'https://example.com/typed-meanwhile' } })
  resolveCreate(buildJsonResponse(createdLinkBody, 201))

  await waitFor(() => expect(onLinkCreatedMock).toHaveBeenCalledOnce())
  expect(screen.getByLabelText('Long URL')).toHaveProperty('value', 'https://example.com/typed-meanwhile')
})

test('AC-S1-7: shows a server error on url under the URL input', async () => {
  const urlErrorMessage = 'Enter a full URL that starts with http:// or https://.'
  fetchMock.mockResolvedValue(
    buildJsonResponse({ status: 400, title: 'One or more validation errors occurred.', errors: { url: [urlErrorMessage] } }, 400, 'application/problem+json'),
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
  ['a 500 ProblemDetails', () => fetchMock.mockResolvedValue(buildJsonResponse({ status: 500, title: 'An error occurred' }, 500, 'application/problem+json'))],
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

function buildProblemResponse(status: number, fieldErrors: Record<string, string[]>): Response {
  return buildJsonResponse({ status, title: 'One or more validation errors occurred.', errors: fieldErrors }, status, 'application/problem+json')
}

test('AC-S4-6: sends the optional custom code and clears it after the create', async () => {
  fetchMock.mockResolvedValue(buildJsonResponse({ ...createdLinkBody, code: 'My-Link', shortUrl: 'http://localhost:5185/My-Link' }, 201))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  fireEvent.change(screen.getByLabelText(/custom code/i), { target: { value: 'My-Link' } })
  submitUrl('https://example.com/a/long/path')

  await screen.findByRole('link', { name: 'http://localhost:5185/My-Link' })
  const [, requestInit] = fetchMock.mock.calls[0]
  expect(requestInit?.body).toBe(JSON.stringify({ url: 'https://example.com/a/long/path', customCode: 'My-Link' }))
  expect(screen.getByLabelText(/custom code/i)).toHaveProperty('value', '')
})

test('AC-S4-6: shows a 409 server error on customCode under the custom code input and keeps both values', async () => {
  const customCodeErrorMessage = 'This code is already taken. Choose another code.'
  fetchMock.mockResolvedValue(buildProblemResponse(409, { customCode: [customCodeErrorMessage] }))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  fireEvent.change(screen.getByLabelText(/custom code/i), { target: { value: 'taken-code' } })
  submitUrl('https://example.com/a/long/path')

  const customCodeError = await screen.findByText(customCodeErrorMessage)
  const customCodeInput = screen.getByLabelText(/custom code/i)
  expect(customCodeInput.getAttribute('aria-invalid')).toBe('true')
  expect(customCodeInput.getAttribute('aria-describedby')).toBe(customCodeError.id)
  expect(customCodeInput).toHaveProperty('value', 'taken-code')
  expect(screen.getByLabelText('Long URL').getAttribute('aria-invalid')).toBeNull()
  expect(screen.getByLabelText('Long URL')).toHaveProperty('value', 'https://example.com/a/long/path')
  expect(screen.queryByRole('alert')).toBeNull()
})

test('AC-S4-6: shows errors on url and customCode from one 400 under their own inputs', async () => {
  const urlErrorMessage = 'Enter a full URL that starts with http:// or https://.'
  const customCodeErrorMessage = 'Use 3 to 32 characters: letters a to z or A to Z, digits, hyphens (-) or underscores (_).'
  fetchMock.mockResolvedValue(buildProblemResponse(400, { url: [urlErrorMessage], customCode: [customCodeErrorMessage] }))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)

  fireEvent.change(screen.getByLabelText(/custom code/i), { target: { value: 'a/b' } })
  submitUrl('not a url')

  const customCodeError = await screen.findByText(customCodeErrorMessage)
  const urlError = screen.getByText(urlErrorMessage)
  expect(screen.getByLabelText(/custom code/i).getAttribute('aria-describedby')).toBe(customCodeError.id)
  expect(screen.getByLabelText('Long URL').getAttribute('aria-describedby')).toBe(urlError.id)
})

test('AC-S4-6: editing an input clears only that input error', async () => {
  const urlErrorMessage = 'Enter a URL.'
  const customCodeErrorMessage = 'Use 3 to 32 characters: letters a to z or A to Z, digits, hyphens (-) or underscores (_).'
  fetchMock.mockResolvedValue(buildProblemResponse(400, { url: [urlErrorMessage], customCode: [customCodeErrorMessage] }))
  render(<CreateLinkForm onLinkCreated={onLinkCreatedMock} />)
  fireEvent.change(screen.getByLabelText(/custom code/i), { target: { value: 'a/b' } })
  submitUrl('')
  await screen.findByText(customCodeErrorMessage)

  fireEvent.change(screen.getByLabelText(/custom code/i), { target: { value: 'my-code' } })

  expect(screen.queryByText(customCodeErrorMessage)).toBeNull()
  expect(screen.getByLabelText(/custom code/i).getAttribute('aria-invalid')).toBeNull()
  expect(screen.getByText(urlErrorMessage)).toBeTruthy()

  fireEvent.change(screen.getByLabelText('Long URL'), { target: { value: 'https://example.com/fixed' } })

  expect(screen.queryByText(urlErrorMessage)).toBeNull()
  expect(screen.getByLabelText('Long URL').getAttribute('aria-invalid')).toBeNull()
})
