import { useState } from 'react'
import {
  createLink,
  type CreateLinkField,
  type CreateLinkRequest,
  type CreateLinkResult,
  type LinkResponse,
} from '../api/linksClient'

export type CreateLinkState = { status: 'idle' } | { status: 'submitting' } | CreateLinkResult

export function useCreateLink(onLinkCreated: (createdLink: LinkResponse) => void) {
  const [createLinkState, setCreateLinkState] = useState<CreateLinkState>({ status: 'idle' })

  async function submitLink(createLinkRequest: CreateLinkRequest) {
    setCreateLinkState({ status: 'submitting' })
    const createLinkResult = await createLink(createLinkRequest)
    setCreateLinkState(createLinkResult)
    if (createLinkResult.status === 'created') {
      onLinkCreated(createLinkResult.link)
    }
  }

  // A field error describes the value that was sent, so it no longer applies once the user edits that field.
  function clearFieldError(editedField: CreateLinkField) {
    setCreateLinkState((currentState) => {
      if (currentState.status !== 'invalid' || currentState.fieldErrors[editedField] === undefined) {
        return currentState
      }
      const remainingFieldErrors = { ...currentState.fieldErrors }
      delete remainingFieldErrors[editedField]
      return { status: 'invalid', fieldErrors: remainingFieldErrors }
    })
  }

  return { createLinkState, submitLink, clearFieldError }
}
