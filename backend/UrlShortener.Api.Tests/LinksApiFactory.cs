using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace UrlShortener.Api.Tests;

/// <summary>
/// Starts the API against a temporary SQLite file and a temporary web root. One instance serves one test class.
/// </summary>
public sealed class LinksApiFactory : WebApplicationFactory<Program>
{
    public const string PublicBaseUrl = "https://sho.rt";

    public const string StubIndexHtml = "<!DOCTYPE html><title>Stub React app</title>";
    public const string StubFaviconSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>";

    private readonly string databaseFilePath =
        Path.Combine(Path.GetTempPath(), $"urlshortener-tests-{Guid.NewGuid():N}.db");

    // The real wwwroot may or may not be built, so the static file middleware reads a stub folder instead.
    private readonly string webRootPath =
        Path.Combine(Path.GetTempPath(), $"urlshortener-tests-wwwroot-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(webRootPath);
        File.WriteAllText(Path.Combine(webRootPath, "index.html"), StubIndexHtml);
        File.WriteAllText(Path.Combine(webRootPath, "favicon.svg"), StubFaviconSvg);
        builder.ConfigureServices(services =>
        {
            services.Configure<DefaultFilesOptions>(options => options.FileProvider = new PhysicalFileProvider(webRootPath));
            services.Configure<StaticFileOptions>(options => options.FileProvider = new PhysicalFileProvider(webRootPath));
        });
        builder.UseSetting("ConnectionStrings:Links", $"Data Source={databaseFilePath}");
        builder.UseSetting("ShortLinks:PublicBaseUrl", PublicBaseUrl);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            File.Delete(databaseFilePath + suffix);
        }

        Directory.Delete(webRootPath, recursive: true);
    }
}
