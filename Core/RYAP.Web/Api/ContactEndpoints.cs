using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using RYAP.Core;

namespace RYAP.Web.Api;

internal static class ContactEndpoints
{
    public const string MessagePolicy = "messages";

    public static IEndpointRouteBuilder MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/messages", SendAsync)
            .WithTags("Contact")
            .RequireRateLimiting(MessagePolicy);

        return app;
    }

    /// <summary>
    /// Passes a visitor's message to the crew by email, with the sender as the reply address.
    /// 202 once it's on its way; 503 when emails are off.
    /// </summary>
    private static async Task<Results<Accepted, ValidationProblem, ProblemHttpResult>> SendAsync(
        ContactMessage message,
        IValidator<ContactMessage> validator,
        IContactService contact,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(message, cancellationToken);

        if (!validation.IsValid)
            return TypedResults.ValidationProblem(validation.ToDictionary());

        return await contact.SendAsync(message, cancellationToken) switch
        {
            ContactResult.Sent => TypedResults.Accepted((string?)null),
            ContactResult.Unavailable => TypedResults.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Messages are off",
                detail: "The site isn't set up to send email just now."),
            _ => TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError)
        };
    }
}
