using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using UrlShortener.Api.Data;

namespace UrlShortener.Api.Tests;

public sealed class LinkHistoryTests(LinksApiFactory factory) : IClassFixture<LinksApiFactory>
{
    private const string LinksPath = "/api/links";

    private sealed record LinkResponseBody(string Code, string ShortUrl, string Url, DateTime CreatedAt);

    [Fact]
    public async Task ListLinks_ReturnsCreatedLinksNewestFirst()
    {
        var client = factory.CreateClient();
        var firstLink = await CreateLinkAsync(client, "https://example.com/history/first");
        var secondLink = await CreateLinkAsync(client, "https://example.com/history/second");
        var thirdLink = await CreateLinkAsync(client, "https://example.com/history/third");

        var response = await client.GetAsync(LinksPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var listedLinks = await response.Content.ReadFromJsonAsync<List<LinkResponseBody>>();
        Assert.NotNull(listedLinks);
        string[] createdCodes = [firstLink.Code, secondLink.Code, thirdLink.Code];
        var listedCreatedLinks = listedLinks.Where(link => createdCodes.Contains(link.Code)).ToList();
        Assert.Equal([thirdLink, secondLink, firstLink], listedCreatedLinks);
    }

    [Fact]
    public async Task ListLinks_ReturnsCreatedAtInUtc()
    {
        var client = factory.CreateClient();
        var createdLink = await CreateLinkAsync(client, "https://example.com/history/utc");

        var response = await client.GetAsync(LinksPath);

        using var listDocument = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var listedLink = listDocument.RootElement.EnumerateArray()
            .Single(link => link.GetProperty("code").GetString() == createdLink.Code);
        Assert.EndsWith("Z", listedLink.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task ListLinks_WithEqualCreatedAt_OrdersByIdDescending()
    {
        var sharedCreatedAt = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var olderId = Guid.CreateVersion7(new DateTimeOffset(sharedCreatedAt));
        var newerId = Guid.CreateVersion7(new DateTimeOffset(sharedCreatedAt.AddMilliseconds(1)));
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<LinksDbContext>();
            // Insert the newer id first, so the expected order cannot come from insertion order.
            dbContext.Links.Add(new Link
            {
                Id = newerId,
                Code = "tie-newer",
                Url = "https://example.com/tie/newer",
                CreatedAt = sharedCreatedAt,
            });
            dbContext.Links.Add(new Link
            {
                Id = olderId,
                Code = "tie-older",
                Url = "https://example.com/tie/older",
                CreatedAt = sharedCreatedAt,
            });
            await dbContext.SaveChangesAsync();
        }

        var listedLinks = await factory.CreateClient().GetFromJsonAsync<List<LinkResponseBody>>(LinksPath);

        var tiedCodes = listedLinks!.Select(link => link.Code).Where(code => code.StartsWith("tie-")).ToList();
        Assert.Equal(["tie-newer", "tie-older"], tiedCodes);
    }

    private static async Task<LinkResponseBody> CreateLinkAsync(HttpClient client, string longUrl)
    {
        var createResponse = await client.PostAsJsonAsync(LinksPath, new { url = longUrl });
        createResponse.EnsureSuccessStatusCode();
        var createdLink = await createResponse.Content.ReadFromJsonAsync<LinkResponseBody>();
        return createdLink!;
    }
}
