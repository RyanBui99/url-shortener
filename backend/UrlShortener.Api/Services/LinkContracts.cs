namespace UrlShortener.Api.Services;

public sealed record CreateLinkRequest(string? Url, string? CustomCode);

public sealed record LinkResponse(string Code, string ShortUrl, string Url, DateTime CreatedAt);

public abstract record CreateLinkOutcome
{
    private CreateLinkOutcome()
    {
    }

    public sealed record Created(LinkResponse Link) : CreateLinkOutcome;

    /// <summary>Field errors, keyed by the request property name.</summary>
    public sealed record Invalid(IDictionary<string, string[]> FieldErrors) : CreateLinkOutcome;

    /// <summary>Field errors, keyed by the request property name.</summary>
    public sealed record CustomCodeTaken(IDictionary<string, string[]> FieldErrors) : CreateLinkOutcome;

    public sealed record CodesExhausted : CreateLinkOutcome;
}
