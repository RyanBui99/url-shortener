using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UrlShortener.Api.Data;

namespace UrlShortener.Api.Services;

public sealed class LinkService(
    LinksDbContext dbContext,
    IShortCodeGenerator shortCodeGenerator,
    IOptions<ShortLinkOptions> linkOptions)
{
    // With 36^8 codes, five collisions in a row means something is wrong, not bad luck.
    private const int MaxGeneratedCodeAttempts = 5;
    private const string UrlFieldName = "url";
    private const int SqliteConstraintErrorCode = 19;
    private const int SqliteUniqueConstraintExtendedErrorCode = 2067;

    private readonly Uri publicBaseUrl = linkOptions.Value.PublicBaseUrl!;

    public async Task<CreateLinkOutcome> CreateAsync(string? requestedUrl, CancellationToken cancellationToken)
    {
        var trimmedUrl = requestedUrl?.Trim() ?? "";
        var urlError = FindUrlError(trimmedUrl);
        if (urlError is not null)
        {
            return new CreateLinkOutcome.Invalid(new Dictionary<string, string[]> { [UrlFieldName] = [urlError] });
        }

        for (var attempt = 1; attempt <= MaxGeneratedCodeAttempts; attempt++)
        {
            var link = new Link
            {
                Id = Guid.CreateVersion7(),
                Code = shortCodeGenerator.GenerateCode(),
                Url = trimmedUrl,
                CreatedAt = DateTime.UtcNow,
            };
            dbContext.Links.Add(link);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return new CreateLinkOutcome.Created(ToLinkResponse(link));
            }
            catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
            {
                dbContext.Entry(link).State = EntityState.Detached;
            }
        }

        return new CreateLinkOutcome.CodesExhausted();
    }

    public Task<string?> FindUrlByCodeAsync(string code, CancellationToken cancellationToken) =>
        dbContext.Links
            .Where(link => link.Code == code)
            .Select(link => link.Url)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<LinkResponse>> ListAsync(CancellationToken cancellationToken)
    {
        var storedLinks = await dbContext.Links
            .OrderByDescending(link => link.CreatedAt)
            .ThenByDescending(link => link.Id)
            .ToListAsync(cancellationToken);
        return storedLinks.Select(ToLinkResponse).ToList();
    }

    private string? FindUrlError(string trimmedUrl)
    {
        if (trimmedUrl.Length == 0)
        {
            return "Enter a URL.";
        }

        if (trimmedUrl.Length > Link.MaxUrlLength)
        {
            return $"The URL must be {Link.MaxUrlLength} characters or fewer.";
        }

        if (!Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var parsedUrl)
            || (parsedUrl.Scheme != Uri.UriSchemeHttp && parsedUrl.Scheme != Uri.UriSchemeHttps))
        {
            return "Enter a full URL that starts with http:// or https://.";
        }

        if (PointsAtThisApp(parsedUrl))
        {
            return "This URL points to this app. Enter a URL on another site.";
        }

        return null;
    }

    // A redirect to any alias of this app's host can loop. A trailing dot names the same DNS host, and when the app
    // runs on loopback, every loopback address reaches it.
    private bool PointsAtThisApp(Uri parsedUrl) =>
        string.Equals(ComparableHost(parsedUrl), ComparableHost(publicBaseUrl), StringComparison.OrdinalIgnoreCase)
        || (publicBaseUrl.IsLoopback && parsedUrl.IsLoopback);

    private static string ComparableHost(Uri url) => url.IdnHost.TrimEnd('.');

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteErrorCode: SqliteConstraintErrorCode,
            SqliteExtendedErrorCode: SqliteUniqueConstraintExtendedErrorCode,
        };

    private LinkResponse ToLinkResponse(Link link) =>
        new(link.Code, $"{publicBaseUrl.GetLeftPart(UriPartial.Authority)}/{link.Code}", link.Url, link.CreatedAt);
}
