import { useState } from 'react'
import { createLink, type CreateLinkResult } from '../api/linksClient'

export type CreateLinkState = { status: 'idle' } | { status: 'submitting' } | CreateLinkResult

export function useCreateLink() {
  const [createLinkState, setCreateLinkState] = useState<CreateLinkState>({ status: 'idle' })

  async function submitLink(longUrl: string) {
    setCreateLinkState({ status: 'submitting' })
    setCreateLinkState(await createLink(longUrl))
  }

  return { createLinkState, submitLink }
}
