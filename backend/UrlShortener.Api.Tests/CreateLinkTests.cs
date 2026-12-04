using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UrlShortener.Api.Data;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Tests;

public sealed partial class CreateLinkTests(LinksApiFactory factory) : IClassFixture<LinksApiFactory>
{
    private const string CreateLinkPath = "/api/links";

    [GeneratedRegex("^[a-z0-9]{8}$")]
    private static partial Regex GeneratedCodePattern();

    private sealed record CreatedLinkBody(string Code, string ShortUrl, string Url, DateTime CreatedAt);

    [Fact]
    public async Task ValidUrl_Returns201WithGeneratedCodeAndShortUrl()
    {
        var client = factory.CreateClient();
        var requestedAtUtc = DateTime.UtcNow;

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "https://example.com/some/long/path" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<CreatedLinkBody>();
        Assert.NotNull(createdLink);
        Assert.Matches(GeneratedCodePattern(), createdLink.Code);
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

        var createdLink = await response.Content.ReadFromJsonAsync<CreatedLinkBody>();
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
        var secondLink = await secondResponse.Content.ReadFromJsonAsync<CreatedLinkBody>();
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
        var firstLink = await firstResponse.Content.ReadFromJsonAsync<CreatedLinkBody>();
        var secondLink = await secondResponse.Content.ReadFromJsonAsync<CreatedLinkBody>();
        Assert.NotEqual(firstLink?.Code, secondLink?.Code);

        // Story 2 extends this test to follow both short URLs.
        using var scope = factory.Services.CreateScope();
        var storedCodes = await scope.ServiceProvider.GetRequiredService<LinksDbContext>().Links
            .Where(link => link.Url == repeatedUrl)
            .Select(link => link.Code)
            .ToListAsync();
        Assert.Equal(new[] { firstLink!.Code, secondLink!.Code }.Order(), storedCodes.Order());
    }

    private const int MaxUrlLength = 2048;

    public static TheoryData<string?> InvalidUrls => new()
    {
        null,
        "",
        "   ",
        "not a url",
        "/relative/path",
        "ftp://example.com/file.txt",
        "javascript:alert(1)",
        UrlOfLength(MaxUrlLength + 1),
        $"{LinksApiFactory.PublicBaseUrl}/abc12345",
        "http://SHO.RT/other-port-and-case",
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

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = UrlOfLength(MaxUrlLength) });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task UrlWithSurroundingSpaces_IsStoredTrimmed()
    {
        var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(CreateLinkPath, new { url = "  https://example.com/trimmed \t" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var createdLink = await response.Content.ReadFromJsonAsync<CreatedLinkBody>();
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

    private const string UnexpectedExceptionMessage = "secret-internal-failure-detail";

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

    private static string UrlOfLength(int urlLength)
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

        // No response may expose exception details (CLAUDE.md, AC-S1-5).
        Assert.False(problemDetails.TryGetProperty("exception", out _), rawProblemDetails);
        Assert.DoesNotContain("Exception", rawProblemDetails);
        Assert.DoesNotContain(" at ", rawProblemDetails);
        Assert.DoesNotContain(UnexpectedExceptionMessage, rawProblemDetails);
        return problemDetails;
    }
}
