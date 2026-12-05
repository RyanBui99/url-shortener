using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrlShortener.Api.Data;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Tests;

public sealed partial class CreateLinkTests(LinksApiFactory factory) : IClassFixture<LinksApiFactory>
{
    private const string CreateLinkPath = "/api/links";
    private const string UnexpectedExceptionMessage = "secret-internal-failure-detail";

    [GeneratedRegex("^[a-z0-9]{8}$")]
    private static partial Regex GetGeneratedCodePattern();

    private sealed record LinkResponseBody(string Code, string ShortUrl, string Url, DateTime CreatedAt);

    [Fact]
    public async Task ValidUrl_Returns201WithGeneratedCodeAndShortUrl()
    {
        var client = factory.CreateClient();
        var requestedAtUtc = DateTime.UtcNow;

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/some/long/path" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.NotNull(createdLink);
        Assert.Matches(GetGeneratedCodePattern(), createdLink.Code);
        Assert.Equal($"{LinksApiFactory.PublicBaseUrl}/{createdLink.Code}", createdLink.ShortUrl);
        Assert.Equal("https://example.com/some/long/path", createdLink.Url);
        Assert.Equal(DateTimeKind.Utc, createdLink.CreatedAt.Kind);
        Assert.InRange(createdLink.CreatedAt, requestedAtUtc.AddSeconds(-5), DateTime.UtcNow.AddSeconds(5));
        Assert.Equal(new Uri(createdLink.ShortUrl), response.Headers.Location);
    }

    [Fact]
    public async Task ValidUrl_StoresLinkWithVersion7UuidId()
    {
        const int timeOrderedUuidVersion = 7;
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/uuid-id" });

        var createdLink = await response.Content.ReadFromJsonAsync<LinkResponseBody>();
        using var scope = factory.Services.CreateScope();
        var storedLink = await scope.ServiceProvider.GetRequiredService<LinksDbContext>().Links
            .SingleAsync(link => link.Code == createdLink!.Code);
        Assert.Equal(timeOrderedUuidVersion, storedLink.Id.Version);
    }

    [Fact]
    public async Task GeneratedCodeAlreadyInUse_RetriesWithNewCodeAndReturns201()
    {
        var client = CreateClientWithGenerator(new ScriptedShortCodeGenerator("collide1", "collide1", "fresh001"));

        var firstResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/first" });
        var secondResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/second" });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var secondLink = await secondResponse.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.Equal("fresh001", secondLink?.Code);
    }

    [Fact]
    public async Task GeneratedCodeInUseForFiveAttempts_Returns500ProblemDetails()
    {
        const int maxGeneratedCodeAttempts = 5;
        var generator = new ScriptedShortCodeGenerator("always01");
        var client = CreateClientWithGenerator(generator);

        var firstResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/first" });
        var secondResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/second" });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        await AssertProblemDetailsAsync(secondResponse, HttpStatusCode.InternalServerError);
        Assert.Equal(1 + maxGeneratedCodeAttempts, generator.GeneratedCodeCount);
    }

    [Fact]
    public async Task SameUrlTwice_Returns201WithNewCodeAndStoresBothLinks()
    {
        const string repeatedUrl = "https://example.com/shortened-twice";
        var client = factory.CreateClient();

        var firstResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = repeatedUrl });
        var secondResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = repeatedUrl });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        var firstLink = await firstResponse.Content.ReadFromJsonAsync<LinkResponseBody>();
        var secondLink = await secondResponse.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.NotEqual(firstLink?.Code, secondLink?.Code);

        using var scope = factory.Services.CreateScope();
        var storedCodes = await scope.ServiceProvider.GetRequiredService<LinksDbContext>().Links
            .Where(link => link.Url == repeatedUrl)
            .Select(link => link.Code)
            .ToListAsync();
        Assert.Equal(new[] { firstLink!.Code, secondLink!.Code }.Order(), storedCodes.Order());

        var nonRedirectingClient = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (var shortCode in new[] { firstLink.Code, secondLink.Code })
        {
            var redirectResponse = await nonRedirectingClient.GetAsync($"/{shortCode}");
            Assert.Equal(HttpStatusCode.Found, redirectResponse.StatusCode);
            Assert.Equal(repeatedUrl, redirectResponse.Headers.GetValues("Location").Single());
        }
    }

    [Fact]
    public async Task ValidCustomCode_Returns201WithCodeExactlyAsEntered()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/custom", customCode = "My_Custom-Code1" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.Equal("My_Custom-Code1", createdLink?.Code);
        Assert.Equal($"{LinksApiFactory.PublicBaseUrl}/My_Custom-Code1", createdLink?.ShortUrl);
        Assert.Equal(new Uri($"{LinksApiFactory.PublicBaseUrl}/My_Custom-Code1"), response.Headers.Location);
    }

    [Fact]
    public async Task CustomCodeForUrlThatAlreadyHasLink_Returns201AndKeepsBothLinks()
    {
        const string repeatedUrl = "https://example.com/already-shortened";
        var client = factory.CreateClient();

        var generatedResponse = await client.PostAsJsonAsync(CreateLinkPath, new { url = repeatedUrl });
        var customResponse = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = repeatedUrl, customCode = "second-link" });

        Assert.Equal(HttpStatusCode.Created, generatedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, customResponse.StatusCode);
        var generatedLink = await generatedResponse.Content.ReadFromJsonAsync<LinkResponseBody>();
        using var scope = factory.Services.CreateScope();
        var storedCodes = await scope.ServiceProvider.GetRequiredService<LinksDbContext>().Links
            .Where(link => link.Url == repeatedUrl)
            .Select(link => link.Code)
            .ToListAsync();
        Assert.Equal(new[] { generatedLink!.Code, "second-link" }.Order(), storedCodes.Order());
    }

    [Fact]
    public async Task CustomCodeWithSurroundingSpaces_IsStoredTrimmed()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/trimmed-code", customCode = "  trimmed-code \t" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.Equal("trimmed-code", createdLink?.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task BlankCustomCode_Returns201WithGeneratedCode(string? blankCustomCode)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/blank-code", customCode = blankCustomCode });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.Matches(GetGeneratedCodePattern(), createdLink?.Code);
    }

    [Fact]
    public async Task TakenCustomCode_Returns409WithErrorOnCustomCodeAndKeepsFirstLink()
    {
        var client = factory.CreateClient();

        var firstResponse = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/first-owner", customCode = "taken-code" });
        var secondResponse = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/second-owner", customCode = "taken-code" });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var problemDetails = await AssertProblemDetailsAsync(secondResponse, HttpStatusCode.Conflict);
        Assert.NotEmpty(problemDetails.GetProperty("errors").GetProperty("customCode").EnumerateArray());
        using var scope = factory.Services.CreateScope();
        var storedUrls = await scope.ServiceProvider.GetRequiredService<LinksDbContext>().Links
            .Where(link => link.Code == "taken-code")
            .Select(link => link.Url)
            .ToListAsync();
        Assert.Equal(["https://example.com/first-owner"], storedUrls);
    }

    [Fact]
    public async Task ConcurrentRequestsForSameCustomCode_CreateExactlyOneLink()
    {
        const int concurrentRequestCount = 10;
        var client = factory.CreateClient();

        var responses = await Task.WhenAll(Enumerable.Range(1, concurrentRequestCount).Select(requestNumber =>
            client.PostAsJsonAsync(
                CreateLinkPath,
                new { url = $"https://example.com/racer-{requestNumber}", customCode = "raced-code" })));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        var rejectedResponses = responses.Where(response => response.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(concurrentRequestCount - 1, rejectedResponses.Count);
        foreach (var rejectedResponse in rejectedResponses)
        {
            var problemDetails = await AssertProblemDetailsAsync(rejectedResponse, HttpStatusCode.Conflict);
            Assert.NotEmpty(problemDetails.GetProperty("errors").GetProperty("customCode").EnumerateArray());
        }

        using var scope = factory.Services.CreateScope();
        var storedLinkCount = await scope.ServiceProvider.GetRequiredService<LinksDbContext>().Links
            .CountAsync(link => link.Code == "raced-code");
        Assert.Equal(1, storedLinkCount);
    }

    public static TheoryData<string> InvalidCustomCodes => new()
    {
        "ab",
        new string('a', 33),
        "has space",
        "a/b",
        "dot.code",
        "index.html",
        "ümlaut",
        "api",
        "API",
        "assets",
        "aSSets",
        " api ",
    };

    [Theory]
    [MemberData(nameof(InvalidCustomCodes))]
    public async Task InvalidOrReservedCustomCode_Returns400WithErrorOnCustomCode(string invalidCustomCode)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/invalid-code", customCode = invalidCustomCode });

        var problemDetails = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.NotEmpty(problemDetails.GetProperty("errors").GetProperty("customCode").EnumerateArray());
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abcdefghijklmnopqrstuvwxyz_-0123")]
    [InlineData("api-docs")]
    [InlineData("my-assets")]
    public async Task CustomCodeAtPatternEdgeOrContainingReservedWord_Returns201(string validCustomCode)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            CreateLinkPath,
            new { url = "https://example.com/edge-code", customCode = validCustomCode });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task InvalidUrlAndInvalidCustomCode_Returns400WithBothErrors()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "not a url", customCode = "a/b" });

        var problemDetails = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        var fieldErrors = problemDetails.GetProperty("errors");
        Assert.NotEmpty(fieldErrors.GetProperty("url").EnumerateArray());
        Assert.NotEmpty(fieldErrors.GetProperty("customCode").EnumerateArray());
    }

    public static TheoryData<string?> InvalidUrls => new()
    {
        null,
        "",
        "   ",
        "not a url",
        "/relative/path",
        "ftp://example.com/file.txt",
        "javascript:alert(1)",
        BuildUrlOfLength(Link.MaxUrlLength + 1),
        $"{LinksApiFactory.PublicBaseUrl}/abc12345",
        "http://SHO.RT/other-port-and-case",
        "https://sho.rt./trailing-dot",
    };

    [Theory]
    [MemberData(nameof(InvalidUrls))]
    public async Task InvalidUrl_Returns400WithErrorOnUrl(string? invalidUrl)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = invalidUrl });

        var problemDetails = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.NotEmpty(problemDetails.GetProperty("errors").GetProperty("url").EnumerateArray());
    }

    [Theory]
    [InlineData("http://localhost.:5185/trailing-dot")]
    [InlineData("http://127.0.0.1:5185/ipv4-loopback")]
    [InlineData("http://[::1]:5185/ipv6-loopback")]
    [InlineData("http://0.0.0.0:5185/ipv4-unspecified")]
    [InlineData("http://0:5185/ipv4-unspecified-short-form")]
    [InlineData("http://[::]:5185/ipv6-unspecified")]
    public async Task LoopbackAliasWhenPublicBaseUrlIsLoopback_Returns400WithErrorOnUrl(string loopbackAliasUrl)
    {
        var client = factory
            .WithWebHostBuilder(builder => builder.UseSetting("ShortLinks:PublicBaseUrl", "http://localhost:5185"))
            .CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = loopbackAliasUrl });

        var problemDetails = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.NotEmpty(problemDetails.GetProperty("errors").GetProperty("url").EnumerateArray());
    }

    [Fact]
    public async Task LoopbackUrlWhenPublicBaseUrlIsNotLoopback_Returns201()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "http://127.0.0.1:3000/local-service" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task MissingUrlProperty_Returns400WithErrorOnUrl()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { });

        var problemDetails = await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
        Assert.NotEmpty(problemDetails.GetProperty("errors").GetProperty("url").EnumerateArray());
    }

    [Fact]
    public async Task UrlOfMaxLength_Returns201()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = BuildUrlOfLength(Link.MaxUrlLength) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task UrlWithSurroundingSpaces_IsStoredTrimmed()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "  https://example.com/trimmed \t" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<LinkResponseBody>();
        Assert.Equal("https://example.com/trimmed", createdLink?.Url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("[]")]
    public async Task MissingOrMalformedJsonBody_Returns400ProblemDetails(string rawBody)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsync(
            CreateLinkPath,
            new StringContent(rawBody, Encoding.UTF8, "application/json"));

        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest);
    }

    private sealed class ThrowingShortCodeGenerator : IShortCodeGenerator
    {
        public string GenerateCode() => throw new InvalidOperationException(UnexpectedExceptionMessage);
    }

    [Fact]
    public async Task UnexpectedException_Returns500ProblemDetailsWithoutExceptionDetails()
    {
        var client = CreateClientWithGenerator(new ThrowingShortCodeGenerator());

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/boom" });

        await AssertProblemDetailsAsync(response, HttpStatusCode.InternalServerError);
    }

    private static string BuildUrlOfLength(int urlLength)
    {
        const string urlPrefix = "https://example.com/";
        return urlPrefix + new string('a', urlLength - urlPrefix.Length);
    }

    private HttpClient CreateClientWithGenerator(IShortCodeGenerator shortCodeGenerator) =>
        factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton(shortCodeGenerator)))
            .CreateClient();

    private static async Task<JsonElement> AssertProblemDetailsAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var rawProblemDetails = await response.Content.ReadAsStringAsync();
        var problemDetails = JsonSerializer.Deserialize<JsonElement>(rawProblemDetails);
        Assert.Equal((int)expectedStatus, problemDetails.GetProperty("status").GetInt32());

        Assert.False(problemDetails.TryGetProperty("exception", out _), rawProblemDetails);
        Assert.DoesNotContain("Exception", rawProblemDetails);
        Assert.DoesNotContain(" at ", rawProblemDetails);
        Assert.DoesNotContain(UnexpectedExceptionMessage, rawProblemDetails);
        return problemDetails;
    }
}
