using GameRetrospective.Api.Contracts.Auth;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Models;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameRetrospective.Api.Tests.Unit;

public sealed class RegistrationServiceTests(Integration.AuthWebApplicationFactory factory)
    : IClassFixture<Integration.AuthWebApplicationFactory>
{
    [Fact]
    public async Task RegisterAsync_AssignsOnlyAuthorAndDoesNotAcceptRoleInput()
    {
        using var client = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        SetHttpContext(scope);
        var email = $"service-author-{Guid.NewGuid():N}@example.com";

        var result = await scope.ServiceProvider.GetRequiredService<IAccountService>().RegisterAsync(
            new RegisterRequest("Service Author", email, "StrongPassword1!", "StrongPassword1!"));

        Assert.True(result.Succeeded);
        Assert.Equal(AuthConstants.AuthorRole, result.Profile?.Role);
        Assert.DoesNotContain(typeof(RegisterRequest).GetProperties(), property =>
            property.Name.Contains("Role", StringComparison.OrdinalIgnoreCase));
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal([AuthConstants.AuthorRole], await userManager.GetRolesAsync(user));
    }

    [Fact]
    public async Task RegisterAsync_MapsIdentityPasswordErrorsToPasswordField()
    {
        using var client = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        SetHttpContext(scope);

        var result = await scope.ServiceProvider.GetRequiredService<IAccountService>().RegisterAsync(
            new RegisterRequest(
                "Service Author",
                $"weak-{Guid.NewGuid():N}@example.com",
                "alllowercasepassword",
                "alllowercasepassword"));

        Assert.False(result.Succeeded);
        Assert.False(result.IsConflict);
        Assert.Contains("Password", result.Errors.Keys);
        Assert.All(result.Errors["Password"], error => Assert.False(string.IsNullOrWhiteSpace(error)));
    }

    [Fact]
    public async Task RegisterAsync_AuditContainsNoSubmittedEmailOrPassword()
    {
        using var client = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        SetHttpContext(scope);
        var email = $"audit-{Guid.NewGuid():N}@example.com";
        const string password = "StrongPassword1!";

        var result = await scope.ServiceProvider.GetRequiredService<IAccountService>().RegisterAsync(
            new RegisterRequest("Audit Author", email, password, password));

        Assert.True(result.Succeeded);
        var auditEvents = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .SecurityAuditEvents
            .Where(item => item.UserId == result.UserId)
            .Select(item => new
            {
                item.EventType,
                item.Outcome,
                item.ReasonCode,
                item.CorrelationId,
                item.RemoteAddress,
                item.UserAgent
            })
            .ToListAsync();
        Assert.Contains(auditEvents, item => item.EventType == SecurityAuditEventType.RegistrationSucceeded);
        var serializedAudit = System.Text.Json.JsonSerializer.Serialize(auditEvents);
        Assert.DoesNotContain(email, serializedAudit, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(password, serializedAudit, StringComparison.Ordinal);
    }

    private static void SetHttpContext(AsyncServiceScope scope)
    {
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
    }
}
