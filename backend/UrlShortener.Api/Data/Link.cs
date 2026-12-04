namespace UrlShortener.Api.Data;

public sealed class Link
{
    public const int MaxCodeLength = 32;
    public const int MaxUrlLength = 2048;

    public Guid Id { get; set; }

    public required string Code { get; set; }

    public required string Url { get; set; }

    /// <summary>UTC. The EF Core SQLite provider cannot sort by DateTimeOffset.</summary>
    public DateTime CreatedAt { get; set; }
}
