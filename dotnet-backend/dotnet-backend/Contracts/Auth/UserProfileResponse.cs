namespace GameRetrospective.Api.Contracts.Auth;

public sealed record UserProfileResponse(string DisplayName, string Email, string Role);
