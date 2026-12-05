import { useState, type SubmitEvent } from 'react'
import type { LinkResponse } from '../api/linksClient'
import { useCreateLink } from '../hooks/useCreateLink'

const urlInputId = 'long-url'
const urlErrorId = 'long-url-error'
const customCodeInputId = 'custom-code'
const customCodeErrorId = 'custom-code-error'

type CreateLinkFormProps = {
  onLinkCreated: (createdLink: LinkResponse) => void
}

export function CreateLinkForm({ onLinkCreated }: CreateLinkFormProps) {
  const [longUrl, setLongUrl] = useState('')
  const [customCode, setCustomCode] = useState('')
  const { createLinkState, submitLink, clearFieldError } = useCreateLink((createdLink) => {
    // The inputs stay editable during a create, so keep anything typed since the submit.
    setLongUrl((currentUrl) => (currentUrl.trim() === createdLink.url ? '' : currentUrl))
    setCustomCode((currentCode) => (currentCode.trim() === createdLink.code ? '' : currentCode))
    onLinkCreated(createdLink)
  })

  const isSubmitting = createLinkState.status === 'submitting'
  const fieldErrors = createLinkState.status === 'invalid' ? createLinkState.fieldErrors : {}
  const urlError = fieldErrors.url
  const customCodeError = fieldErrors.customCode

  function handleSubmit(submitEvent: SubmitEvent<HTMLFormElement>) {
    submitEvent.preventDefault()
    void submitLink({ url: longUrl, customCode })
  }

  return (
    // noValidate: the server owns URL validation, and its message appears under the input.
    <form className="create-link" onSubmit={handleSubmit} noValidate>
      <label className="field-label" htmlFor={urlInputId}>
        Long URL
      </label>
      <div className="joined-field" data-invalid={urlError !== undefined || undefined}>
        <input
          id={urlInputId}
          name="url"
          type="url"
          inputMode="url"
          autoComplete="url"
          placeholder="https://example.com/a/long/path"
          value={longUrl}
          onChange={(changeEvent) => {
            setLongUrl(changeEvent.target.value)
            clearFieldError('url')
          }}
          aria-invalid={urlError !== undefined || undefined}
          aria-describedby={urlError !== undefined ? urlErrorId : undefined}
        />
        <button type="submit" disabled={isSubmitting}>
          {isSubmitting ? 'Shortening…' : 'Shorten'}
        </button>
      </div>

      {urlError !== undefined && (
        <p className="field-error" id={urlErrorId}>
          {urlError}
        </p>
      )}

      <label className="field-label custom-code-label" htmlFor={customCodeInputId}>
        Custom code <span className="optional-marker">(optional)</span>
      </label>
      <div className="joined-field" data-invalid={customCodeError !== undefined || undefined}>
        <input
          id={customCodeInputId}
          name="customCode"
          type="text"
          autoComplete="off"
          autoCapitalize="off"
          spellCheck={false}
          placeholder="my-link"
          value={customCode}
          onChange={(changeEvent) => {
            setCustomCode(changeEvent.target.value)
            clearFieldError('customCode')
          }}
          aria-invalid={customCodeError !== undefined || undefined}
          aria-describedby={customCodeError !== undefined ? customCodeErrorId : undefined}
        />
      </div>

      {customCodeError !== undefined && (
        <p className="field-error" id={customCodeErrorId}>
          {customCodeError}
        </p>
      )}

      {createLinkState.status === 'failed' && (
        <p className="form-error" role="alert">
          Could not create the link. Check your connection and try again.
        </p>
      )}

      {createLinkState.status === 'created' && (
        <div className="short-link-result" role="status">
          <span className="short-link-label">Your short link</span>
          <a className="short-link" href={createLinkState.link.shortUrl}>
            {createLinkState.link.shortUrl}
          </a>
        </div>
      )}
    </form>
  )
}
