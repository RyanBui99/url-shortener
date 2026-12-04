import type { LinkHistoryState } from '../hooks/useLinkHistory'

const historyHeadingId = 'history-heading'

const createdAtFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' })

type LinkHistoryProps = {
  linkHistoryState: LinkHistoryState
}

export function LinkHistory({ linkHistoryState }: LinkHistoryProps) {
  return (
    <section className="history-section" aria-labelledby={historyHeadingId}>
      <h2 id={historyHeadingId}>Your links</h2>

      {linkHistoryState.status === 'loading' && (
        <p className="history-message" role="status">
          Loading your links…
        </p>
      )}

      {linkHistoryState.status === 'failed' && (
        <p className="history-message form-error" role="alert">
          Could not load your links. Reload the page to try again.
        </p>
      )}

      {linkHistoryState.status === 'loaded' && linkHistoryState.links.length === 0 && (
        <p className="history-message">No links yet. Links you shorten appear here.</p>
      )}

      {linkHistoryState.status === 'loaded' && linkHistoryState.links.length > 0 && (
        <table className="history-table" aria-labelledby={historyHeadingId}>
          <thead>
            <tr>
              <th scope="col">Short link</th>
              <th scope="col">Long URL</th>
              <th scope="col">Created</th>
            </tr>
          </thead>
          <tbody>
            {linkHistoryState.links.map((link) => (
              <tr key={link.code}>
                <td>
                  <a className="short-link" href={link.shortUrl}>
                    {link.shortUrl}
                  </a>
                </td>
                <td className="history-long-url">{link.url}</td>
                <td className="history-created-at">
                  <time dateTime={link.createdAt}>{createdAtFormat.format(new Date(link.createdAt))}</time>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}
