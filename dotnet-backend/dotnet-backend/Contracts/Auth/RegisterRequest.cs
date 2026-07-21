using System.ComponentModel.DataAnnotations;

namespace GameRetrospective.Api.Contracts.Auth;

public sealed class RegisterRequest(
    string displayName,
    string email,
    string password,
    string confirmPassword)
{
    [Required, StringLength(50, MinimumLength = 2)]
    public string DisplayName { get; } = displayName;

    [Required, TrimmedEmailAddress]
    public string Email { get; } = email;

    [Required, StringLength(256, MinimumLength = 12)]
    public string Password { get; } = password;

    [Required, StringLength(256, MinimumLength = 12), Compare(nameof(Password))]
    public string ConfirmPassword { get; } = confirmPassword;
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class TrimmedEmailAddressAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not string email)
        {
            return ValidationResult.Success;
        }

        var trimmedEmail = email.Trim();
        return trimmedEmail.Length <= 254 && new EmailAddressAttribute().IsValid(trimmedEmail)
            ? ValidationResult.Success
            : new ValidationResult("The Email field is not a valid e-mail address.");
    }
}
