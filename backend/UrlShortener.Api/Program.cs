using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UrlShortener.Api.Data;
using UrlShortener.Api.Endpoints;
using UrlShortener.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
// The default in Development throws, and the developer exception page then exposes the exception.
// Without the throw, a bad body is a plain 400 in every environment, and UseStatusCodePages adds ProblemDetails.
builder.Services.Configure<RouteHandlerOptions>(routeHandlerOptions => routeHandlerOptions.ThrowOnBadRequest = false);
builder.Services
    .AddOptions<ShortLinkOptions>()
    .Bind(builder.Configuration.GetSection(ShortLinkOptions.SectionName))
    .Validate(
        shortLinkOptions => shortLinkOptions.PublicBaseUrl is { IsAbsoluteUri: true },
        $"{ShortLinkOptions.SectionName}:{nameof(ShortLinkOptions.PublicBaseUrl)} must be an absolute URL.")
    .ValidateOnStart();
builder.Services.AddDbContext<LinksDbContext>((serviceProvider, dbContextOptions) =>
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var hostEnvironment = serviceProvider.GetRequiredService<IHostEnvironment>();
    var connectionStringBuilder = new SqliteConnectionStringBuilder(configuration.GetConnectionString("Links"));
    // A relative file path resolves against the project folder, so the database stays outside bin/.
    connectionStringBuilder.DataSource = Path.GetFullPath(connectionStringBuilder.DataSource, hostEnvironment.ContentRootPath);
    dbContextOptions.UseSqlite(connectionStringBuilder.ToString());
});
builder.Services.AddSingleton<IShortCodeGenerator, RandomShortCodeGenerator>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<LinkService>();

var app = builder.Build();

using (var migrationScope = app.Services.CreateScope())
{
    migrationScope.ServiceProvider.GetRequiredService<LinksDbContext>().Database.Migrate();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
// Static files skip a request that already matched an endpoint, and /{code} matches /favicon.svg.
// Routing after static files lets a real file win.
app.UseRouting();

app.MapLinkEndpoints();

app.Run();
