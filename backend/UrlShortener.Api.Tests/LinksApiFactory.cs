using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace UrlShortener.Api.Tests;

/// <summary>
/// Starts the API against a temporary SQLite file. One instance serves one test class.
/// </summary>
public sealed class LinksApiFactory : WebApplicationFactory<Program>
{
    public const string PublicBaseUrl = "https://sho.rt";

    private readonly string databaseFilePath =
        Path.Combine(Path.GetTempPath(), $"urlshortener-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Links", $"Data Source={databaseFilePath}");
        builder.UseSetting("Links:PublicBaseUrl", PublicBaseUrl);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            File.Delete(databaseFilePath + suffix);
        }
    }
}
