import { CreateLinkForm } from './components/CreateLinkForm'
import { LinkHistory } from './components/LinkHistory'
import { useLinkHistory } from './hooks/useLinkHistory'

function App() {
  const { linkHistoryState, addLink } = useLinkHistory()

  return (
    <div className="app">
      <header className="app-header">
        <span className="brand-mark" aria-hidden="true" />
        <span className="brand-name">URL Shortener</span>
      </header>
      <main className="app-main">
        <section className="create-section" aria-labelledby="create-heading">
          <h1 id="create-heading">Shorten a long link</h1>
          <p className="lead">Paste a URL. You get a short link that redirects to it.</p>
          <CreateLinkForm onLinkCreated={addLink} />
        </section>
        <LinkHistory linkHistoryState={linkHistoryState} />
      </main>
    </div>
  )
}

export default App
