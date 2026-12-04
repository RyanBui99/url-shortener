import { useState } from 'react'
import { createLink, type CreateLinkResult, type LinkResponse } from '../api/linksClient'

export type CreateLinkState = { status: 'idle' } | { status: 'submitting' } | CreateLinkResult

export function useCreateLink(onLinkCreated: (createdLink: LinkResponse) => void) {
  const [createLinkState, setCreateLinkState] = useState<CreateLinkState>({ status: 'idle' })

  async function submitLink(longUrl: string) {
    setCreateLinkState({ status: 'submitting' })
    const createLinkResult = await createLink(longUrl)
    setCreateLinkState(createLinkResult)
    if (createLinkResult.status === 'created') {
      onLinkCreated(createLinkResult.link)
    }
  }

  return { createLinkState, submitLink }
}
