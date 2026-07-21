using GameRetrospective.Api.Contracts.Auth;
using GameRetrospective.Api.Models;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GameRetrospective.Api.Tests.Unit;

public sealed class ChangePasswordServiceTests(Integration.AuthWebApplicationFactory factory)
    : IClassFixture<Integration.AuthWebApplicationFactory>
{
    [Fact]
    public async Task ChangePasswordAsync_MapsIdentityPolicyErrorsToNewPassword()
    {
        using var startupClient = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await CreateUserAsync(scope);
        SetHttpContext(scope, user);

        var result = await scope.ServiceProvider.GetRequiredService<IAccountService>().ChangePasswordAsync(
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!.User,
            new ChangePasswordRequest("StrongPassword1!", "alllowercasepassword", "alllowercasepassword"));

        Assert.False(result.Succeeded);
        Assert.Contains(nameof(ChangePasswordRequest.NewPassword), result.Errors.Keys);
    }

    [Fact]
    public async Task ChangePasswordAsync_RejectsSamePasswordWithoutChangingSecurityStamp()
    {
        using var startupClient = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await CreateUserAsync(scope);
        var originalStamp = user.SecurityStamp;
        SetHttpContext(scope, user);

        var result = await scope.ServiceProvider.GetRequiredService<IAccountService>().ChangePasswordAsync(
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!.User,
            new ChangePasswordRequest("StrongPassword1!", "StrongPassword1!", "StrongPassword1!"));

        Assert.False(result.Succeeded);
        Assert.Contains(nameof(ChangePasswordRequest.NewPassword), result.Errors.Keys);
        Assert.Equal(originalStamp, (await scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(user.Id))!.SecurityStamp);
    }

    [Fact]
    public async Task ChangePasswordAsync_SuccessUpdatesSecurityStampAndReportsSessionRefresh()
    {
        using var startupClient = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var user = await CreateUserAsync(scope);
        var originalStamp = user.SecurityStamp;
        SetHttpContext(scope, user);

        var result = await scope.ServiceProvider.GetRequiredService<IAccountService>().ChangePasswordAsync(
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!.User,
            new ChangePasswordRequest("StrongPassword1!", "DifferentPassword2!", "DifferentPassword2!"));

        Assert.True(result.Succeeded);
        Assert.True(result.CurrentSessionRefreshed);
        Assert.NotEqual(originalStamp, (await scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(user.Id))!.SecurityStamp);
    }

    private async Task<ApplicationUser> CreateUserAsync(AsyncServiceScope scope)
    {
        var email = $"password-service-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser
        {
            DisplayName = "Service Author",
            Email = email,
            UserName = email,
            IsActive = true,
            CreatedAtUtc = factory.Time.GetUtcNow(),
            UpdatedAtUtc = factory.Time.GetUtcNow()
        };
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await manager.CreateAsync(user, "StrongPassword1!")).Succeeded);
        Assert.True((await manager.AddToRoleAsync(user, AuthConstants.AuthorRole)).Succeeded);
        return user;
    }

    private static void SetHttpContext(AsyncServiceScope scope, ApplicationUser user)
    {
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var identity = new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(manager.Options.ClaimsIdentity.UserIdClaimType, user.Id)],
            IdentityConstants.ApplicationScheme);
        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new System.Security.Claims.ClaimsPrincipal(identity)
        };
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
    }
}
