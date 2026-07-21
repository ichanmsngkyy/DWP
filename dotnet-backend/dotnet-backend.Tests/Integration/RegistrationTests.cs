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

public sealed class RegistrationTests(AuthWebApplicationFactory factory)
    : IClassFixture<AuthWebApplicationFactory>
{
    [Fact]
    public async Task Register_ValidRequest_CreatesSignedInAuthorAndRedactedAudit()
    {
        using var client = factory.CreateCookieClient();
        var email = $"new-author-{Guid.NewGuid():N}@example.com";

        using var response = await RegisterAsync(client, new
        {
            displayName = "New Author",
            email,
            password = "StrongPassword1!",
            confirmPassword = "StrongPassword1!"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<ProfileBody>();
        Assert.Equal(new ProfileBody("New Author", email, AuthConstants.AuthorRole), profile);
        var authenticationCookie = AuthWebApplicationFactory.GetSetCookie(
            response,
            AuthConstants.AuthenticationCookieName);
        Assert.NotNull(authenticationCookie);
        Assert.Contains("; secure", authenticationCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; httponly", authenticationCookie, StringComparison.OrdinalIgnoreCase);

        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal([AuthConstants.AuthorRole], await userManager.GetRolesAsync(user));

        var audit = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .SecurityAuditEvents.SingleAsync(item =>
                item.UserId == user.Id &&
                item.EventType == SecurityAuditEventType.RegistrationSucceeded);
        var serializedAudit = System.Text.Json.JsonSerializer.Serialize(new
        {
            audit.EventType,
            audit.Outcome,
            audit.ReasonCode,
            audit.CorrelationId,
            audit.RemoteAddress,
            audit.UserAgent
        });
        Assert.DoesNotContain("StrongPassword1!", serializedAudit, StringComparison.Ordinal);
        Assert.DoesNotContain(email, serializedAudit, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_NormalizedDuplicateAndRepeatedSubmission_CreateOnlyOneAccount()
    {
        using var firstClient = factory.CreateCookieClient();
        using var repeatedClient = factory.CreateCookieClient();
        using var normalizedClient = factory.CreateCookieClient();
        var localPart = $"duplicate-{Guid.NewGuid():N}";
        var email = $"{localPart}@example.com";
        var payload = new
        {
            displayName = "First Author",
            email,
            password = "StrongPassword1!",
            confirmPassword = "StrongPassword1!"
        };

        var firstRequest = RegisterAsync(firstClient, payload);
        var repeatedRequest = RegisterAsync(repeatedClient, payload);
        var repeatedResponses = await Task.WhenAll(firstRequest, repeatedRequest);
        using var first = repeatedResponses.Single(response => response.StatusCode == HttpStatusCode.Created);
        using var repeated = repeatedResponses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        using var normalizedDuplicate = await RegisterAsync(normalizedClient, new
        {
            payload.displayName,
            email = $"  {localPart.ToUpperInvariant()}@EXAMPLE.COM  ",
            payload.password,
            payload.confirmPassword
        });

        Assert.Equal(HttpStatusCode.Conflict, normalizedDuplicate.StatusCode);
        Assert.Equal(ApiProblemCodes.RegistrationConflict, (await repeated.Content.ReadFromJsonAsync<ProblemBody>())?.Code);

        await using var scope = factory.Services.CreateAsyncScope();
        var normalizedEmail = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>()
            .NormalizeEmail(email);
        var count = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .Users.CountAsync(user => user.NormalizedEmail == normalizedEmail);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Register_InvalidFields_ReturnsFieldValidationWithoutCreatingAccount()
    {
        using var client = factory.CreateCookieClient();
        var email = $"invalid-{Guid.NewGuid():N}@example.com";

        using var response = await RegisterAsync(client, new
        {
            displayName = "x",
            email,
            password = "short",
            confirmPassword = "different"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationBody>();
        Assert.Contains("DisplayName", problem!.Errors.Keys);
        Assert.Contains("Password", problem.Errors.Keys);
        Assert.Contains("ConfirmPassword", problem.Errors.Keys);

        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Null(await scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>()
            .FindByEmailAsync(email));
    }

    [Fact]
    public async Task Register_InjectedRoleData_CannotGrantAdmin()
    {
        using var client = factory.CreateCookieClient();
        var email = $"role-injection-{Guid.NewGuid():N}@example.com";

        using var response = await RegisterAsync(client, new
        {
            displayName = "Safe Author",
            email,
            password = "StrongPassword1!",
            confirmPassword = "StrongPassword1!",
            role = AuthConstants.AdminRole
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(AuthConstants.AuthorRole, (await response.Content.ReadFromJsonAsync<ProfileBody>())?.Role);

        await using var scope = factory.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal([AuthConstants.AuthorRole], await userManager.GetRolesAsync(user));
        Assert.False(await userManager.IsInRoleAsync(user, AuthConstants.AdminRole));
    }

    private async Task<HttpResponseMessage> RegisterAsync(HttpClient client, object payload)
    {
        var token = await factory.GetAntiforgeryTokenAsync(client);
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(
            HttpMethod.Post,
            "/api/auth/register",
            token,
            JsonContent.Create(payload));
        return await client.SendAsync(request);
    }

    private sealed record ProfileBody(string DisplayName, string Email, string Role);
    private sealed record ProblemBody(string Code);
    private sealed record ValidationBody(Dictionary<string, string[]> Errors);
}
