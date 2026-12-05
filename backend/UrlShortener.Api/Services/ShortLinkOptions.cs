namespace UrlShortener.Api.Services;

public sealed class ShortLinkOptions
{
    public const string SectionName = "ShortLinks";

    /// <summary>The origin that serves /{code}. Builds short URLs, and its host is rejected as a target.</summary>
    public Uri? PublicBaseUrl { get; set; }
}
