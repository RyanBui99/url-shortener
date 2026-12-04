import { useState, type FormEvent } from 'react'
import type { LinkResponse } from '../api/linksClient'
import { useCreateLink } from '../hooks/useCreateLink'

const urlInputId = 'long-url'
const urlErrorId = 'long-url-error'

type CreateLinkFormProps = {
  onLinkCreated: (createdLink: LinkResponse) => void
}

export function CreateLinkForm({ onLinkCreated }: CreateLinkFormProps) {
  const [longUrl, setLongUrl] = useState('')
  const { createLinkState, submitLink } = useCreateLink((createdLink) => {
    // The input stays editable during a create, so keep anything typed since the submit.
    setLongUrl((currentUrl) => (currentUrl.trim() === createdLink.url ? '' : currentUrl))
    onLinkCreated(createdLink)
  })

  const isSubmitting = createLinkState.status === 'submitting'
  const urlError = createLinkState.status === 'invalid' ? createLinkState.fieldErrors.url : undefined

  function handleSubmit(submitEvent: FormEvent<HTMLFormElement>) {
    submitEvent.preventDefault()
    void submitLink(longUrl)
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
          onChange={(changeEvent) => setLongUrl(changeEvent.target.value)}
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
