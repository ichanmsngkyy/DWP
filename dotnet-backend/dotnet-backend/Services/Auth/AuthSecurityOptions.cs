namespace GameRetrospective.Api.Services.Auth;

public sealed class AuthSecurityOptions
{
    public const string SectionName = "AuthSecurity";

    public string LoginIdentifierHashKey { get; init; } = string.Empty;

    public static bool HasValidLoginIdentifierHashKey(string value)
    {
        try
        {
            return Convert.FromBase64String(value).Length >= 32;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
