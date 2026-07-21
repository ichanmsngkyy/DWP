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

public sealed class LoginLogoutTests(AuthWebApplicationFactory factory)
    : IClassFixture<AuthWebApplicationFactory>
{
    [Fact]
    public async Task Login_ValidCredentials_SetsSecureSessionCookieAndWritesRedactedAudit()
    {
        var (email, _) = await CreateUserAsync(isActive: true);
        using var client = factory.CreateCookieClient();

        using var response = await LoginAsync(client, email, "StrongPassword1!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = AuthWebApplicationFactory.GetSetCookie(response, AuthConstants.AuthenticationCookieName);
        Assert.NotNull(cookie);
        Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires=", cookie, StringComparison.OrdinalIgnoreCase);

        await using var scope = factory.Services.CreateAsyncScope();
        var audit = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .SecurityAuditEvents.Where(item => item.EventType == SecurityAuditEventType.LoginSucceeded)
            .OrderByDescending(item => item.Id).FirstAsync();
        var serialized = System.Text.Json.JsonSerializer.Serialize(audit);
        Assert.DoesNotContain(email, serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StrongPassword1!", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_UnknownWrongInactiveAndBlocked_ReturnIdenticalGenericProblem()
    {
        var (knownEmail, _) = await CreateUserAsync(isActive: true);
        var (inactiveEmail, _) = await CreateUserAsync(isActive: false);
        var unknownEmail = $"unknown-{Guid.NewGuid():N}@example.com";

        using var client = factory.CreateCookieClient();
        var token = await factory.GetAntiforgeryTokenAsync(client);
        var wrong = await FailedLoginBodyAsync(client, token, knownEmail, "WrongPassword1!");
        var unknown = await FailedLoginBodyAsync(client, token, unknownEmail, "WrongPassword1!");
        var inactive = await FailedLoginBodyAsync(client, token, inactiveEmail, "StrongPassword1!");
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await FailedLoginBodyAsync(client, token, knownEmail, "WrongPassword1!");
        }
        var blocked = await FailedLoginBodyAsync(client, token, knownEmail, "StrongPassword1!");

        Assert.Equal(wrong, unknown);
        Assert.Equal(wrong, inactive);
        Assert.Equal(wrong, blocked);
        Assert.Equal(new ProblemBody("Authentication failed.", 401, ApiProblemCodes.AuthenticationFailed), wrong);
    }

    [Fact]
    public async Task Login_WithoutAntiforgeryToken_IsRejected()
    {
        using var client = factory.CreateCookieClient();
        using var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "visitor@example.com",
            password = "StrongPassword1!"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ApiProblemCodes.AntiforgeryValidationFailed,
            (await response.Content.ReadFromJsonAsync<ProblemBody>())?.Code);
    }

    [Fact]
    public async Task Logout_UpdatesSecurityStampAndCopiedCookieCannotAccessProtectedEndpoint()
    {
        var (email, userId) = await CreateUserAsync(isActive: true);
        using var client = factory.CreateCookieClient();
        using var login = await LoginAsync(client, email, "StrongPassword1!");
        var setCookie = AuthWebApplicationFactory.GetSetCookie(login, AuthConstants.AuthenticationCookieName)!;
        var copiedCookie = setCookie[..setCookie.IndexOf(';')];

        string oldStamp;
        await using (var beforeScope = factory.Services.CreateAsyncScope())
        {
            oldStamp = (await beforeScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
                .FindByIdAsync(userId))!.SecurityStamp!;
        }

        using var logout = await PostAsync(client, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        await using (var afterScope = factory.Services.CreateAsyncScope())
        {
            var user = await afterScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
                .FindByIdAsync(userId);
            Assert.NotEqual(oldStamp, user!.SecurityStamp);
        }

        using var copiedClient = factory.CreateCookieClient();
        copiedClient.DefaultRequestHeaders.Add("Cookie", copiedCookie);
        using var copiedLogout = await PostAsync(copiedClient, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.Unauthorized, copiedLogout.StatusCode);
    }

    private async Task<(string Email, string UserId)> CreateUserAsync(bool isActive)
    {
        using var client = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var email = $"login-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser
        {
            DisplayName = "Login Author",
            Email = email,
            UserName = email,
            IsActive = isActive,
            CreatedAtUtc = factory.Time.GetUtcNow(),
            UpdatedAtUtc = factory.Time.GetUtcNow()
        };
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await manager.CreateAsync(user, "StrongPassword1!")).Succeeded);
        Assert.True((await manager.AddToRoleAsync(user, AuthConstants.AuthorRole)).Succeeded);
        return (email, user.Id);
    }

    private static async Task<ProblemBody> FailedLoginBodyAsync(
        HttpClient client,
        AntiforgeryToken token,
        string email,
        string password)
    {
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(
            HttpMethod.Post, "/api/auth/login", token, JsonContent.Create(new { email, password }));
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProblemBody>())!;
    }

    private async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        var token = await factory.GetAntiforgeryTokenAsync(client);
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(
            HttpMethod.Post, "/api/auth/login", token, JsonContent.Create(new { email, password }));
        return await client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> PostAsync(HttpClient client, string path)
    {
        var token = await factory.GetAntiforgeryTokenAsync(client);
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(HttpMethod.Post, path, token);
        return await client.SendAsync(request);
    }

    private sealed record ProblemBody(string Title, int Status, string Code);
}
