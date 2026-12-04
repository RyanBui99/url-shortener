using System.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Endpoints;

public static class LinkEndpoints
{
    public static IEndpointRouteBuilder MapLinkEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/links", CreateLinkAsync);
        return endpoints;
    }

    private static async Task<Results<Created<LinkResponse>, ValidationProblem, ProblemHttpResult>> CreateLinkAsync(
        CreateLinkRequest request,
        LinkService linkService,
        CancellationToken cancellationToken)
    {
        var outcome = await linkService.CreateAsync(request.Url, cancellationToken);
        return outcome switch
        {
            CreateLinkOutcome.Created created => TypedResults.Created(created.Link.ShortUrl, created.Link),
            CreateLinkOutcome.Invalid invalid => TypedResults.ValidationProblem(invalid.FieldErrors),
            CreateLinkOutcome.CodesExhausted => TypedResults.Problem(
                title: "Could not create a short code.",
                detail: "Every generated code was already in use. Try again.",
                statusCode: StatusCodes.Status500InternalServerError),
            _ => throw new UnreachableException($"Unhandled outcome {outcome.GetType().Name}."),
        };
    }
}
