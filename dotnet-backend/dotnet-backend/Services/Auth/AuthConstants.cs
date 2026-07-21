namespace GameRetrospective.Api.Services.Auth;

public static class AuthConstants
{
    public const string AuthorRole = "Author";
    public const string AdminRole = "Admin";
    public const string PublicRegistrationRole = AuthorRole;

    public const string AuthorPolicy = "AuthorOnly";
    public const string AdminPolicy = "AdminOnly";
    public const string CsrfRateLimitPolicy = "CsrfToken";

    public const string AuthenticationCookieName = "__Host-GameRetro.Auth";
    public const string AntiforgeryCookieName = "__Host-GameRetro.Xsrf";
    public const string AntiforgeryHeaderName = "X-XSRF-TOKEN";

    public static IReadOnlyList<string> ApplicationRoles { get; } = [AuthorRole, AdminRole];
}
