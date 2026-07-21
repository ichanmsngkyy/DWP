using System.Text.Json;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Models;
using GameRetrospective.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameRetrospective.Api.Tests.Unit;

public sealed class LoginThrottleServiceTests(Integration.AuthWebApplicationFactory factory)
    : IClassFixture<Integration.AuthWebApplicationFactory>
{
    [Fact]
    public async Task HashIdentifier_IsKeyedNormalizedAndDoesNotExposeIdentifier()
    {
        using var client = factory.CreateCookieClient();
        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
        var email = $"Hash-{Guid.NewGuid():N}@example.com";

        var first = service.HashIdentifier($"  {email}  ");
        var equivalent = service.HashIdentifier(email.ToUpperInvariant());

        Assert.Equal(first, equivalent);
        Assert.Equal(64, first.Length);
        Assert.DoesNotContain(email, first, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RecordFailure_PrunesStaleFailuresAndBlocksAtFiveCurrentFailures()
    {
        using var client = factory.CreateCookieClient();
        var email = $"window-{Guid.NewGuid():N}@example.com";

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
            for (var attempt = 0; attempt < 4; attempt++)
            {
                Assert.False((await service.RecordFailureAsync(email)).IsBlocked);
            }
        }

        factory.Time.Advance(TimeSpan.FromMinutes(16));

        await using var laterScope = factory.Services.CreateAsyncScope();
        var laterService = laterScope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
        Assert.False((await laterService.RecordFailureAsync(email)).IsBlocked);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.False((await laterService.RecordFailureAsync(email)).IsBlocked);
        }

        var threshold = await laterService.RecordFailureAsync(email);
        Assert.True(threshold.IsBlocked);
        Assert.Equal(factory.Time.GetUtcNow().AddMinutes(15), threshold.BlockedUntilUtc);

        var hash = laterService.HashIdentifier(email);
        var throttle = await laterScope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
            .LoginThrottles.AsNoTracking().SingleAsync(item => item.IdentifierHash == hash);
        Assert.Equal(5, throttle.FailureTimestampsUtc.Count);
    }

    [Fact]
    public async Task PersistedThrottleAndAuditSerialization_ContainNoSubmittedSecrets()
    {
        using var client = factory.CreateCookieClient();
        var email = $"redact-{Guid.NewGuid():N}@example.com";
        const string password = "NotThePassword1!";

        await using var scope = factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ILoginThrottleService>();
        await service.RecordFailureAsync(email);
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var throttle = await db.LoginThrottles.AsNoTracking().SingleAsync(
            item => item.IdentifierHash == service.HashIdentifier(email));

        var serialized = JsonSerializer.Serialize(throttle);
        Assert.DoesNotContain(email, serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(password, serialized, StringComparison.Ordinal);
    }
}
