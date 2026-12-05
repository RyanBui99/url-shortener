using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace UrlShortener.Api.Tests;

public sealed class RedirectTests(LinksApiFactory factory) : IClassFixture<LinksApiFactory>
{
    private const string CreateLinkPath = "/api/links";

    private sealed record LinkResponseBody(string Code);

    [Fact]
    public async Task KnownCode_Returns302WithLocationOfLongUrl()
    {
        const string longUrl = "https://example.com/some/long/path?query=1#section";
        var client = CreateNonRedirectingClient();
        var shortCode = await CreateLinkAsync(client, longUrl);

        var response = await client.GetAsync($"/{shortCode}");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(longUrl, response.Headers.GetValues("Location").Single());
    }

    [Fact]
    public async Task KnownCodeOfNonAsciiUrl_Returns302WithAsciiLocation()
    {
        var client = CreateNonRedirectingClient();
        var shortCode = await CreateLinkAsync(client, "https://bücher.example/straße?suche=ä");

        var response = await client.GetAsync($"/{shortCode}");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(
            "https://xn--bcher-kva.example/stra%C3%9Fe?suche=%C3%A4",
            response.Headers.GetValues("Location").Single());
    }

    [Fact]
    public async Task UnknownCode_Returns404WithHtmlPage()
    {
        const string unknownCode = "nolink42";
        var client = CreateNonRedirectingClient();

        var response = await client.GetAsync($"/{unknownCode}");

        await AssertNotFoundPageAsync(response, unknownCode);
    }

    [Fact]
    public async Task CodeInOtherCase_Returns404WithHtmlPage()
    {
        var client = CreateNonRedirectingClient();
        var shortCode = await CreateLinkAsync(client, "https://example.com/case-sensitive");
        var upperCaseCode = shortCode.ToUpperInvariant();

        var response = await client.GetAsync($"/{upperCaseCode}");

        await AssertNotFoundPageAsync(response, upperCaseCode);
    }

    [Fact]
    public async Task CustomCodesThatDifferOnlyInCase_AreTwoLinksThatEachRedirectToTheirOwnUrl()
    {
        var client = CreateNonRedirectingClient();
        var upperCaseCodeResponse = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/upper", customCode = "My-Link" });
        var lowerCaseCodeResponse = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/lower", customCode = "my-link" });

        Assert.Equal(HttpStatusCode.Created, upperCaseCodeResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, lowerCaseCodeResponse.StatusCode);
        var upperCaseRedirect = await client.GetAsync("/My-Link");
        var lowerCaseRedirect = await client.GetAsync("/my-link");
        Assert.Equal(HttpStatusCode.Found, upperCaseRedirect.StatusCode);
        Assert.Equal("https://example.com/upper", upperCaseRedirect.Headers.GetValues("Location").Single());
        Assert.Equal(HttpStatusCode.Found, lowerCaseRedirect.StatusCode);
        Assert.Equal("https://example.com/lower", lowerCaseRedirect.Headers.GetValues("Location").Single());
    }

    private static async Task AssertNotFoundPageAsync(HttpResponseMessage response, string requestedCode)
    {
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        var notFoundPage = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("<!DOCTYPE html>", notFoundPage);
        Assert.Contains("<title>", notFoundPage);
        // The page does not echo the code, so a crafted path cannot inject markup.
        Assert.DoesNotContain(requestedCode, notFoundPage);
    }

    private HttpClient CreateNonRedirectingClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> CreateLinkAsync(HttpClient client, string longUrl)
    {
        var createResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = longUrl });
        createResponse.EnsureSuccessStatusCode();
        var createdLink = await createResponse.Content.ReadFromJsonAsync<LinkResponseBody>();
        return createdLink!.Code;
    }
}
