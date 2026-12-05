using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace UrlShortener.Api.Tests;

public sealed class SpaHostingTests(LinksApiFactory factory) : IClassFixture<LinksApiFactory>
{
    [Fact]
    public async Task Root_Returns200WithReactAppIndexHtml()
    {
        var client = CreateNonRedirectingClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(LinksApiFactory.StubIndexHtml, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SingleSegmentStaticFile_IsServedInsteadOfShortCodeLookup()
    {
        var client = CreateNonRedirectingClient();

        var response = await client.GetAsync("/favicon.svg");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(LinksApiFactory.StubFaviconSvg, await response.Content.ReadAsStringAsync());
    }

    private HttpClient CreateNonRedirectingClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
}
