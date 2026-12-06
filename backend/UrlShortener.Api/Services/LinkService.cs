using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UrlShortener.Api.Data;

namespace UrlShortener.Api.Services;

public sealed partial class LinkService(
    LinksDbContext dbContext,
    IShortCodeGenerator shortCodeGenerator,
    IOptions<ShortLinkOptions> shortLinkOptions,
    TimeProvider timeProvider)
{
    // With 36^8 codes, five collisions in a row means something is wrong, not bad luck.
    private const int MaxGeneratedCodeAttempts = 5;
    private const int MinCustomCodeLength = 3;
    private const string UrlFieldName = "url";
    private const string CustomCodeFieldName = "customCode";
    private const int SqliteConstraintErrorCode = 19;
    private const int SqliteUniqueConstraintExtendedErrorCode = 2067;

    // The first path segments the app serves itself. ASP.NET Core routes ignore case, so any case is reserved.
    private static readonly string[] ReservedCodes = ["api", "assets"];

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex GetCustomCodePattern();

    private readonly Uri publicBaseUrl = shortLinkOptions.Value.PublicBaseUrl!;

    public async Task<CreateLinkOutcome> CreateAsync(
        string? requestedUrl,
        string? requestedCustomCode,
        CancellationToken cancellationToken)
    {
        var trimmedUrl = requestedUrl?.Trim() ?? "";
        var trimmedCustomCode = requestedCustomCode?.Trim() ?? "";
        var hasCustomCode = trimmedCustomCode.Length > 0;
        var fieldErrors = new Dictionary<string, string[]>();
        if (FindUrlError(trimmedUrl) is { } urlError)
        {
            fieldErrors[UrlFieldName] = [urlError];
        }

        if (hasCustomCode && FindCustomCodeError(trimmedCustomCode) is { } customCodeError)
        {
            fieldErrors[CustomCodeFieldName] = [customCodeError];
        }

        if (fieldErrors.Count > 0)
        {
            return new CreateLinkOutcome.Invalid(fieldErrors);
        }

        if (hasCustomCode)
        {
            var customLink = BuildLink(trimmedCustomCode, trimmedUrl);
            dbContext.Links.Add(customLink);
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return new CreateLinkOutcome.Created(ToLinkResponse(customLink));
            }
            catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
            {
                dbContext.Entry(customLink).State = EntityState.Detached;
                return new CreateLinkOutcome.CustomCodeTaken(new Dictionary<string, string[]>
                {
                    [CustomCodeFieldName] = ["This code is already taken. Choose another code."],
                });
            }
        }

        for (var attempt = 1; attempt <= MaxGeneratedCodeAttempts; attempt++)
        {
            var link = BuildLink(shortCodeGenerator.GenerateCode(), trimmedUrl);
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

    private Link BuildLink(string code, string trimmedUrl) => new()
    {
        Id = Guid.CreateVersion7(),
        Code = code,
        Url = trimmedUrl,
        CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
    };

    private static string? FindCustomCodeError(string trimmedCustomCode)
    {
        if (trimmedCustomCode.Length is < MinCustomCodeLength or > Link.MaxCodeLength
            || !GetCustomCodePattern().IsMatch(trimmedCustomCode))
        {
            return $"Use {MinCustomCodeLength} to {Link.MaxCodeLength} characters: "
                + "letters a to z or A to Z, digits, hyphens (-) or underscores (_).";
        }

        if (ReservedCodes.Contains(trimmedCustomCode, StringComparer.OrdinalIgnoreCase))
        {
            return "This code is reserved. Choose another code.";
        }

        return null;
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
    // runs on loopback, every loopback address reaches it. So does the unspecified address (0.0.0.0 or [::]) on
    // macOS and Linux, although Uri.IsLoopback is false for it.
    private bool PointsAtThisApp(Uri parsedUrl) =>
        string.Equals(GetComparableHost(parsedUrl), GetComparableHost(publicBaseUrl), StringComparison.OrdinalIgnoreCase)
        || (publicBaseUrl.IsLoopback && (parsedUrl.IsLoopback || IsUnspecifiedAddress(parsedUrl)));

    private static string GetComparableHost(Uri url) => url.IdnHost.TrimEnd('.');

    private static bool IsUnspecifiedAddress(Uri url) =>
        IPAddress.TryParse(url.DnsSafeHost, out var hostAddress)
        && (hostAddress.Equals(IPAddress.Any) || hostAddress.Equals(IPAddress.IPv6Any));

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqliteException
        {
            SqliteErrorCode: SqliteConstraintErrorCode,
            SqliteExtendedErrorCode: SqliteUniqueConstraintExtendedErrorCode,
        };

    private LinkResponse ToLinkResponse(Link link) =>
        new(link.Code, $"{publicBaseUrl.GetLeftPart(UriPartial.Authority)}/{link.Code}", link.Url, link.CreatedAt);
}
