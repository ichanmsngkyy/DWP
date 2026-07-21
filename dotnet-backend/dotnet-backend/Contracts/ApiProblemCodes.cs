using Microsoft.AspNetCore.Mvc;

namespace GameRetrospective.Api.Contracts;

public static class ApiProblemCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string AuthenticationFailed = "authentication_failed";
    public const string Unauthorized = "unauthorized";
    public const string Forbidden = "forbidden";
    public const string AntiforgeryValidationFailed = "antiforgery_validation_failed";
    public const string RateLimitExceeded = "rate_limit_exceeded";
    public const string RegistrationConflict = "registration_conflict";
    public const string UnexpectedError = "unexpected_error";

    public static ProblemDetails Create(int status, string title, string code, string? instance = null)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Instance = instance
        };
        problem.Extensions["code"] = code;
        return problem;
    }
}
