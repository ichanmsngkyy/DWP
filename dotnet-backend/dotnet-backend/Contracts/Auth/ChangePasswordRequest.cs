using System.ComponentModel.DataAnnotations;

namespace GameRetrospective.Api.Contracts.Auth;

public sealed class ChangePasswordRequest(
    string currentPassword,
    string newPassword,
    string confirmNewPassword)
{
    [Required, StringLength(256)]
    public string CurrentPassword { get; } = currentPassword;

    [Required, StringLength(256, MinimumLength = 12)]
    public string NewPassword { get; } = newPassword;

    [Required, StringLength(256, MinimumLength = 12), Compare(nameof(NewPassword))]
    public string ConfirmNewPassword { get; } = confirmNewPassword;
}
