import { useEffect, useState } from 'react'
import { listLinks, type LinkResponse, type ListLinksResult } from '../api/linksClient'

export type LinkHistoryState = { status: 'loading' } | ListLinksResult

export function useLinkHistory() {
  const [linkHistoryState, setLinkHistoryState] = useState<LinkHistoryState>({ status: 'loading' })

  useEffect(() => {
    // A response that arrives after unmount, such as the first of StrictMode's two runs, must not set state.
    let isCancelled = false
    void listLinks().then((listLinksResult) => {
      if (!isCancelled) {
        setLinkHistoryState(listLinksResult)
      }
    })
    return () => {
      isCancelled = true
    }
  }, [])

  // While loading or failed there is no list to add to; the new link appears after the next load.
  function addLink(createdLink: LinkResponse) {
    setLinkHistoryState((currentState) =>
      currentState.status === 'loaded' ? { status: 'loaded', links: [createdLink, ...currentState.links] } : currentState,
    )
  }

  return { linkHistoryState, addLink }
}
