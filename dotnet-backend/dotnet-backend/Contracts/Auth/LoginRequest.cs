using System.ComponentModel.DataAnnotations;

namespace GameRetrospective.Api.Contracts.Auth;

public sealed class LoginRequest(string email, string password)
{
    [Required, TrimmedEmailAddress]
    public string Email { get; } = email;

    [Required, MaxLength(256)]
    public string Password { get; } = password;
}
