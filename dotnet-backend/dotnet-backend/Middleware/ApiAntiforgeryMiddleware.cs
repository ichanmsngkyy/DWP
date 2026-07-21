using GameRetrospective.Api.Contracts;
using Microsoft.AspNetCore.Antiforgery;

namespace GameRetrospective.Api.Middleware;

public sealed class ApiAntiforgeryMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        if (context.Request.Path.StartsWithSegments("/api") &&
            !HttpMethods.IsGet(context.Request.Method) &&
            !HttpMethods.IsHead(context.Request.Method) &&
            !HttpMethods.IsOptions(context.Request.Method) &&
            !HttpMethods.IsTrace(context.Request.Method))
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(
                    ApiProblemCodes.Create(
                        StatusCodes.Status400BadRequest,
                        "Antiforgery validation failed.",
                        ApiProblemCodes.AntiforgeryValidationFailed,
                        context.Request.Path),
                    cancellationToken: context.RequestAborted);
                return;
            }
        }

        await next(context);
    }
}
