using GameRetrospective.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace GameRetrospective.Api.Contracts.Auth;

public sealed class AuthenticationProblem : ProblemDetails
{
    public const string PublicTitle = "Authentication failed.";

    public static AuthenticationProblem Create(string instance)
    {
        var problem = new AuthenticationProblem
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = PublicTitle,
            Instance = instance
        };
        problem.Extensions["code"] = ApiProblemCodes.AuthenticationFailed;
        return problem;
    }
}
