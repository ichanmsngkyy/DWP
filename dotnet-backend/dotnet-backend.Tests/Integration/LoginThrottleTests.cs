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

public sealed class LoginThrottleTests(AuthWebApplicationFactory factory)
    : IClassFixture<AuthWebApplicationFactory>
{
    [Fact]
    public async Task FiveConcurrentFailures_AreNotLostAndBlockKnownIdentifier()
    {
        var email = await CreateUserAsync();
        using var client = factory.CreateCookieClient();
        var token = await factory.GetAntiforgeryTokenAsync(client);
        var attempts = Enumerable.Range(0, 5)
            .Select(_ => LoginAsync(client, token, email, "WrongPassword1!"));

        using var responses = new ResponseSet(await Task.WhenAll(attempts));

        Assert.All(responses.Items, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
        var throttle = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .LoginThrottles.AsNoTracking().SingleAsync(item => item.IdentifierHash == service.HashIdentifier(email));
        Assert.Equal(5, throttle.FailureTimestampsUtc.Count);
        Assert.True(throttle.BlockedUntilUtc > factory.Time.GetUtcNow());

        using var validPasswordWhileBlocked = await LoginAsync(client, token, email, "StrongPassword1!");
        Assert.Equal(HttpStatusCode.Unauthorized, validPasswordWhileBlocked.StatusCode);
    }

    [Fact]
    public async Task UnknownIdentifier_IsThrottledWithoutPersistingRawIdentifier_AndUnblocksAfterWindow()
    {
        var email = $"missing-{Guid.NewGuid():N}@example.com";
        using var client = factory.CreateCookieClient();
        var token = await factory.GetAntiforgeryTokenAsync(client);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failed = await LoginAsync(client, token, email, "WrongPassword1!");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        factory.Time.Advance(TimeSpan.FromMinutes(15).Add(TimeSpan.FromSeconds(1)));
        using var afterWindow = await LoginAsync(client, token, email, "WrongPassword1!");
        Assert.Equal(HttpStatusCode.Unauthorized, afterWindow.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
        var throttle = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .LoginThrottles.AsNoTracking().SingleAsync(item => item.IdentifierHash == service.HashIdentifier(email));
        Assert.Single(throttle.FailureTimestampsUtc);
        Assert.DoesNotContain(email, System.Text.Json.JsonSerializer.Serialize(throttle), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SuccessfulLogin_ResetsThrottle_AndSessionExpiresAfterThirtyMinutesIdle()
    {
        var email = await CreateUserAsync();
        using var client = factory.CreateCookieClient();
        var token = await factory.GetAntiforgeryTokenAsync(client);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var failed = await LoginAsync(client, token, email, "WrongPassword1!");
        }

        using var success = await LoginAsync(client, token, email, "StrongPassword1!");
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
            Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
                .LoginThrottles.AnyAsync(item => item.IdentifierHash == service.HashIdentifier(email)));
        }

        factory.Time.Advance(TimeSpan.FromMinutes(30).Add(TimeSpan.FromSeconds(1)));
        using var expired = await PostAsync(client, "/api/auth/logout");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    private async Task<string> CreateUserAsync()
    {
        using var client = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var email = $"throttle-{Guid.NewGuid():N}@example.com";
        var now = factory.Time.GetUtcNow();
        var user = new ApplicationUser
        {
            DisplayName = "Throttle Author", Email = email, UserName = email, IsActive = true,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await manager.CreateAsync(user, "StrongPassword1!")).Succeeded);
        Assert.True((await manager.AddToRoleAsync(user, AuthConstants.AuthorRole)).Succeeded);
        return email;
    }

    private async Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password)
    {
        var token = await factory.GetAntiforgeryTokenAsync(client);
        return await LoginAsync(client, token, email, password);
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

    private async Task<HttpResponseMessage> PostAsync(HttpClient client, string path)
    {
        var token = await factory.GetAntiforgeryTokenAsync(client);
        using var request = AuthWebApplicationFactory.CreateAntiforgeryRequest(HttpMethod.Post, path, token);
        return await client.SendAsync(request);
    }

    private sealed class ResponseSet(HttpResponseMessage[] items) : IDisposable
    {
        public HttpResponseMessage[] Items { get; } = items;
        public void Dispose()
        {
            foreach (var item in Items) item.Dispose();
        }
    }
}
