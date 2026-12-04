using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Endpoints;

public static class LinkEndpoints
{
    public static IEndpointRouteBuilder MapLinkEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/links", CreateLinkAsync);
        endpoints.MapGet("/api/links", ListLinksAsync);
        endpoints.MapGet("/{code}", FollowLinkAsync);
        return endpoints;
    }

    private static async Task<Ok<IReadOnlyList<LinkResponse>>> ListLinksAsync(
        LinkService linkService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await linkService.ListAsync(cancellationToken));

    private static async Task<Results<RedirectHttpResult, ContentHttpResult>> FollowLinkAsync(
        string code,
        LinkService linkService,
        CancellationToken cancellationToken)
    {
        var longUrl = await linkService.FindUrlByCodeAsync(code, cancellationToken);
        if (longUrl is null)
        {
            return TypedResults.Content(NotFoundPage.Html, "text/html", Encoding.UTF8, StatusCodes.Status404NotFound);
        }

        // Kestrel rejects non-ASCII header values. IdnHost is the punycode host; AbsoluteUri percent-encodes the rest.
        var parsedUrl = new Uri(longUrl);
        var asciiUrl = new UriBuilder(parsedUrl) { Host = parsedUrl.IdnHost }.Uri.AbsoluteUri;
        return TypedResults.Redirect(asciiUrl);
    }

    private static async Task<Results<Created<LinkResponse>, ValidationProblem, ProblemHttpResult>> CreateLinkAsync(
        CreateLinkRequest request,
        LinkService linkService,
        CancellationToken cancellationToken)
    {
        var outcome = await linkService.CreateAsync(request.Url, request.CustomCode, cancellationToken);
        return outcome switch
        {
            CreateLinkOutcome.Created created => TypedResults.Created(created.Link.ShortUrl, created.Link),
            CreateLinkOutcome.Invalid invalid => TypedResults.ValidationProblem(invalid.FieldErrors),
            // TypedResults.ValidationProblem always sends 400, so the 409 builds its validation body directly.
            CreateLinkOutcome.CustomCodeTaken taken => TypedResults.Problem(
                new HttpValidationProblemDetails(taken.FieldErrors)
                {
                    Title = "The custom code is already taken.",
                    Status = StatusCodes.Status409Conflict,
                }),
            CreateLinkOutcome.CodesExhausted => TypedResults.Problem(
                title: "Could not create a short code.",
                detail: "Every generated code was already in use. Try again.",
                statusCode: StatusCodes.Status500InternalServerError),
            _ => throw new UnreachableException($"Unhandled outcome {outcome.GetType().Name}."),
        };
    }
}
