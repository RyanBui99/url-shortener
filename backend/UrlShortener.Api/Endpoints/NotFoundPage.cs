namespace UrlShortener.Api.Endpoints;

public static class NotFoundPage
{
    public const string Html = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>Link not found</title>
          <style>
            body {
              margin: 0;
              min-height: 100vh;
              display: grid;
              place-items: center;
              background: #ffffff;
              color: #384959;
              font-family: system-ui, -apple-system, "Segoe UI", Roboto, sans-serif;
              line-height: 1.5;
            }
            main {
              max-width: 28rem;
              margin: 1.5rem;
              padding: 2rem;
              border-radius: 0.75rem;
              background: #eaf3fe;
            }
            .brand-mark { color: #88bdf2; font-weight: 700; letter-spacing: 0.04em; }
            h1 { margin: 0.5rem 0; font-size: 1.5rem; }
            p { margin: 0 0 1rem; color: #56728d; }
            a { color: #384959; font-weight: 600; }
          </style>
        </head>
        <body>
          <main>
            <div class="brand-mark">URL Shortener</div>
            <h1>This short link does not exist</h1>
            <p>Check that you copied the whole link. Short links are case-sensitive.</p>
            <a href="/">Create a short link</a>
          </main>
        </body>
        </html>
        """;
}
