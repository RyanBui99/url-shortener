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

        if (string.Equals(parsedUrl.Host, publicBaseUrl.Host, StringComparison.OrdinalIgnoreCase))
        {
            return "This URL is already a short link of this app. Enter a URL on another site.";
        }

        return null;
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteErrorCode: SqliteConstraintErrorCode,
            SqliteExtendedErrorCode: SqliteUniqueConstraintExtendedErrorCode,
        };

    private LinkResponse ToLinkResponse(Link link) =>
        new(link.Code, $"{publicBaseUrl.GetLeftPart(UriPartial.Authority)}/{link.Code}", link.Url, link.CreatedAt);
}
