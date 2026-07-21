using System.Data;
using System.Security.Cryptography;
using System.Text;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GameRetrospective.Api.Services.Auth;

public interface ILoginThrottleService
{
    string HashIdentifier(string identifier);

    Task<LoginThrottleResult> GetStatusAsync(string identifier, CancellationToken cancellationToken = default);

    Task<LoginThrottleResult> RecordFailureAsync(
        string identifier,
        string? userId = null,
        CancellationToken cancellationToken = default);

    Task ResetAsync(string identifier, string? userId = null, CancellationToken cancellationToken = default);
}

public sealed record LoginThrottleResult(bool IsBlocked, DateTimeOffset? BlockedUntilUtc);

public sealed class LoginThrottleService(
    ApplicationDbContext dbContext,
    ILookupNormalizer normalizer,
    IOptions<AuthSecurityOptions> options,
    TimeProvider timeProvider) : ILoginThrottleService
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private const int FailureThreshold = 5;
    private const int MaximumAttempts = 10;
    private readonly byte[] hashKey = Convert.FromBase64String(options.Value.LoginIdentifierHashKey);

    public string HashIdentifier(string identifier)
    {
        var normalized = normalizer.NormalizeEmail(identifier.Trim()) ?? string.Empty;
        using var hmac = new HMACSHA256(hashKey);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(normalized)));
    }

    public Task<LoginThrottleResult> GetStatusAsync(
        string identifier,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(HashIdentifier(identifier), null, Operation.Status, cancellationToken);

    public Task<LoginThrottleResult> RecordFailureAsync(
        string identifier,
        string? userId = null,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(HashIdentifier(identifier), userId, Operation.Failure, cancellationToken);

    public async Task ResetAsync(
        string identifier,
        string? userId = null,
        CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(HashIdentifier(identifier), userId, Operation.Reset, cancellationToken);
    }

    private async Task<LoginThrottleResult> ExecuteAsync(
        string identifierHash,
        string? userId,
        Operation operation,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            dbContext.ChangeTracker.Clear();
            try
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);
                var now = timeProvider.GetUtcNow();
                var throttle = await dbContext.LoginThrottles.SingleOrDefaultAsync(
                    item => item.IdentifierHash == identifierHash,
                    cancellationToken);

                if (operation == Operation.Reset)
                {
                    if (throttle is not null)
                    {
                        dbContext.LoginThrottles.Remove(throttle);
                    }
                    await ClearIdentityLockoutAsync(userId, cancellationToken);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return new(false, null);
                }

                if (throttle is null)
                {
                    if (operation == Operation.Status)
                    {
                        await transaction.CommitAsync(cancellationToken);
                        return new(false, null);
                    }

                    throttle = new LoginThrottle
                    {
                        IdentifierHash = identifierHash,
                        WindowStartedAtUtc = now,
                        UpdatedAtUtc = now
                    };
                    dbContext.LoginThrottles.Add(throttle);
                }

                Prune(throttle, now);
                if (throttle.BlockedUntilUtc > now)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return new(true, throttle.BlockedUntilUtc);
                }

                throttle.BlockedUntilUtc = null;
                if (operation == Operation.Failure)
                {
                    throttle.FailureTimestampsUtc.Add(now);
                    throttle.WindowStartedAtUtc = throttle.FailureTimestampsUtc[0];
                    if (throttle.FailureTimestampsUtc.Count >= FailureThreshold)
                    {
                        throttle.BlockedUntilUtc = now.Add(Window);
                        await SetIdentityLockoutAsync(userId, throttle.BlockedUntilUtc.Value, cancellationToken);
                    }
                }

                throttle.UpdatedAtUtc = now;
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new(throttle.BlockedUntilUtc > now, throttle.BlockedUntilUtc);
            }
            catch (Exception exception) when (attempt < MaximumAttempts && IsRetryable(exception))
            {
                await Task.Delay(
                    TimeSpan.FromMilliseconds(Random.Shared.Next(5, 25) * attempt),
                    cancellationToken);
            }
        }

        throw new InvalidOperationException("The login throttle operation exhausted its concurrency retries.");
    }

    private static void Prune(LoginThrottle throttle, DateTimeOffset now)
    {
        var cutoff = now.Subtract(Window);
        throttle.FailureTimestampsUtc.RemoveAll(timestamp => timestamp < cutoff);
        if (throttle.FailureTimestampsUtc.Count > 0)
        {
            throttle.WindowStartedAtUtc = throttle.FailureTimestampsUtc[0];
        }
        else
        {
            throttle.WindowStartedAtUtc = now;
        }
    }

    private async Task SetIdentityLockoutAsync(
        string? userId,
        DateTimeOffset blockedUntilUtc,
        CancellationToken cancellationToken)
    {
        if (userId is null)
        {
            return;
        }

        var user = await dbContext.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is not null)
        {
            user.LockoutEnd = blockedUntilUtc;
        }
    }

    private async Task ClearIdentityLockoutAsync(string? userId, CancellationToken cancellationToken)
    {
        if (userId is null)
        {
            return;
        }

        var user = await dbContext.Users.SingleOrDefaultAsync(item => item.Id == userId, cancellationToken);
        if (user is not null)
        {
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
        }
    }

    private static bool IsRetryable(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException ||
                current is SqlException { Number: 1205 or 2601 or 2627 or 3960 })
            {
                return true;
            }
        }

        return false;
    }

    private enum Operation
    {
        Status,
        Failure,
        Reset
    }
}
