import { CreateLinkForm } from './components/CreateLinkForm'

function App() {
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
          <CreateLinkForm />
        </section>
      </main>
    </div>
  )
}

export default App
