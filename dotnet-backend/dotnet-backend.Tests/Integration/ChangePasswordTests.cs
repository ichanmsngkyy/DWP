using System.Net;
using System.Net.Http.Json;
using GameRetrospective.Api.Contracts;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Models;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameRetrospective.Api.Tests.Integration;

public sealed class ChangePasswordTests(AuthWebApplicationFactory factory)
    : IClassFixture<AuthWebApplicationFactory>
{
    private const string CurrentPassword = "StrongPassword1!";
    private const string NewPassword = "DifferentPassword2!";

    [Fact]
    public async Task ChangePassword_AnonymousUser_ReturnsUnauthorized()
    {
        using var client = factory.CreateCookieClient();
        var token = await factory.GetAntiforgeryTokenAsync(client);

        using var response = await ChangePasswordAsync(client, token, CurrentPassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_InvalidRequests_ReturnFieldValidationAndKeepCurrentPassword()
    {
        var user = await CreateUserAsync();
        using var client = factory.CreateCookieClient();
        var loginToken = await factory.GetAntiforgeryTokenAsync(client);
        using var login = await LoginAsync(client, loginToken, user.Email, CurrentPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = await factory.GetAntiforgeryTokenAsync(client);
        var cases = new[]
        {
            ("WrongPassword1!", "DifferentPassword2!", "DifferentPassword2!", "CurrentPassword"),
            (CurrentPassword, "alllowercasepassword", "alllowercasepassword", "NewPassword"),
            (CurrentPassword, CurrentPassword, CurrentPassword, "NewPassword"),
            (CurrentPassword, "DifferentPassword2!", "DifferentPassword3!", "ConfirmNewPassword")
        };

        foreach (var item in cases)
        {
            using var response = await ChangePasswordAsync(client, token, item.Item1, item.Item2, item.Item3);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemBody>();
            Assert.Equal(ApiProblemCodes.ValidationFailed, problem?.Code);
            Assert.Contains(item.Item4, problem!.Errors.Keys, StringComparer.OrdinalIgnoreCase);
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var storedUser = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .FindByIdAsync(user.UserId);
        Assert.True(await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
            .CheckPasswordAsync(storedUser!, CurrentPassword));
    }

    [Fact]
    public async Task ChangePassword_SucceedsRefreshesCurrentSessionInvalidatesOtherSessionAndRedactsAudit()
    {
        var user = await CreateUserAsync();
        using var currentClient = factory.CreateCookieClient();
        using var otherClient = factory.CreateCookieClient();
        var loginToken = await factory.GetAntiforgeryTokenAsync(currentClient);
        var otherToken = await factory.GetAntiforgeryTokenAsync(otherClient);
        using var currentLogin = await LoginAsync(currentClient, loginToken, user.Email, CurrentPassword);
        using var otherLogin = await LoginAsync(otherClient, otherToken, user.Email, CurrentPassword);
        Assert.Equal(HttpStatusCode.OK, currentLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherLogin.StatusCode);
        var token = await factory.GetAntiforgeryTokenAsync(currentClient);

        using var changed = await ChangePasswordAsync(
            currentClient, token, CurrentPassword, NewPassword, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.NotNull(AuthWebApplicationFactory.GetSetCookie(changed, AuthConstants.AuthenticationCookieName));
        using var currentProfile = await currentClient.GetAsync("/api/profile/me");
        using var otherProfile = await otherClient.GetAsync("/api/profile/me");
        Assert.Equal(HttpStatusCode.OK, currentProfile.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, otherProfile.StatusCode);

        using var oldPasswordClient = factory.CreateCookieClient();
        var oldToken = await factory.GetAntiforgeryTokenAsync(oldPasswordClient);
        using var oldLogin = await LoginAsync(oldPasswordClient, oldToken, user.Email, CurrentPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        using var newPasswordClient = factory.CreateCookieClient();
        var newToken = await factory.GetAntiforgeryTokenAsync(newPasswordClient);
        using var newLogin = await LoginAsync(newPasswordClient, newToken, user.Email, NewPassword);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var audits = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .SecurityAuditEvents
            .Where(item => item.UserId == user.UserId &&
                (item.EventType == SecurityAuditEventType.PasswordChangeSucceeded ||
                 item.EventType == SecurityAuditEventType.SessionsInvalidated))
            .ToListAsync();
        Assert.Contains(audits, item => item.EventType == SecurityAuditEventType.PasswordChangeSucceeded);
        Assert.Contains(audits, item => item.EventType == SecurityAuditEventType.SessionsInvalidated);
        var serialized = System.Text.Json.JsonSerializer.Serialize(audits);
        Assert.DoesNotContain(CurrentPassword, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(NewPassword, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(user.Email, serialized, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<(string Email, string UserId)> CreateUserAsync()
    {
        using var startupClient = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var email = $"password-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser
        {
            DisplayName = "Password Author",
            Email = email,
            UserName = email,
            IsActive = true,
            CreatedAtUtc = factory.Time.GetUtcNow(),
            UpdatedAtUtc = factory.Time.GetUtcNow()
        };
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await manager.CreateAsync(user, CurrentPassword)).Succeeded);
        Assert.True((await manager.AddToRoleAsync(user, AuthConstants.AuthorRole)).Succeeded);
        return (email, user.Id);
    }

    private static async Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        AntiforgeryToken token,
        string email,
        string password)
    {
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(
            HttpMethod.Post, "/api/auth/login", token, JsonContent.Create(new { email, password }));
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> ChangePasswordAsync(
        HttpClient client,
        AntiforgeryToken token,
        string currentPassword,
        string newPassword,
        string confirmNewPassword)
    {
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(
            HttpMethod.Post,
            "/api/profile/change-password",
            token,
            JsonContent.Create(new { currentPassword, newPassword, confirmNewPassword }));
        return await client.SendAsync(request);
    }

    private sealed record ValidationProblemBody(
        string Title,
        int Status,
        string Code,
        Dictionary<string, string[]> Errors);
}
