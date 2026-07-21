using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameRetrospective.Api.Contracts.Auth;
using GameRetrospective.Api.Models;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GameRetrospective.Api.Tests.Integration;

public sealed class ProfileTests(AuthWebApplicationFactory factory)
    : IClassFixture<AuthWebApplicationFactory>
{
    [Fact]
    public async Task GetMe_AnonymousUser_ReturnsUnauthorized()
    {
        using var client = factory.CreateCookieClient();

        using var response = await client.GetAsync("/api/profile/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMe_DerivesCurrentUserFromClaimsAndReturnsOnlySafeFields()
    {
        var first = await CreateUserAsync("First Author");
        var second = await CreateUserAsync("Second Author");
        using var client = factory.CreateCookieClient();
        using var login = await LoginAsync(client, first.Email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var response = await client.GetAsync($"/api/profile/me?userId={second.UserId}&email={Uri.EscapeDataString(second.Email)}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            new UserProfileResponse("First Author", first.Email, AuthConstants.AuthorRole),
            await response.Content.ReadFromJsonAsync<UserProfileResponse>());

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var properties = document.RootElement.EnumerateObject().Select(property => property.Name).ToArray();
        Assert.Equal(["displayName", "email", "role"], properties);
        Assert.DoesNotContain(properties, name =>
            name.Contains("password", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("stamp", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("hash", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<(string Email, string UserId)> CreateUserAsync(string displayName)
    {
        using var startupClient = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var email = $"profile-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser
        {
            DisplayName = displayName,
            Email = email,
            UserName = email,
            IsActive = true,
            CreatedAtUtc = factory.Time.GetUtcNow(),
            UpdatedAtUtc = factory.Time.GetUtcNow()
        };
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await manager.CreateAsync(user, "StrongPassword1!")).Succeeded);
        Assert.True((await manager.AddToRoleAsync(user, AuthConstants.AuthorRole)).Succeeded);
        return (email, user.Id);
    }

    private async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email)
    {
        var token = await factory.GetAntiforgeryTokenAsync(client);
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(
            HttpMethod.Post,
            "/api/auth/login",
            token,
            JsonContent.Create(new { email, password = "StrongPassword1!" }));
        return await client.SendAsync(request);
    }
}
