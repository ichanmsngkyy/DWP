using GameRetrospective.Api.Data;
using GameRetrospective.Api.Models;

namespace GameRetrospective.Api.Services.Auth;

public interface ISecurityAuditService
{
    Task WriteAsync(
        SecurityAuditEventType eventType,
        SecurityAuditOutcome outcome,
        string? userId,
        SecurityAuditReasonCode? reasonCode,
        CancellationToken cancellationToken = default);
}

public sealed class SecurityAuditService(
    ApplicationDbContext dbContext,
    IHttpContextAccessor httpContextAccessor,
    TimeProvider timeProvider,
    ILogger<SecurityAuditService> logger) : ISecurityAuditService
{
    public async Task WriteAsync(
        SecurityAuditEventType eventType,
        SecurityAuditOutcome outcome,
        string? userId,
        SecurityAuditReasonCode? reasonCode,
        CancellationToken cancellationToken = default)
    {
        var context = httpContextAccessor.HttpContext;
        var auditEvent = new SecurityAuditEvent
        {
            UserId = userId,
            EventType = eventType,
            Outcome = outcome,
            ReasonCode = reasonCode?.ToString(),
            OccurredAtUtc = timeProvider.GetUtcNow(),
            CorrelationId = Truncate(context?.TraceIdentifier, 100) ?? Guid.NewGuid().ToString("N"),
            RemoteAddress = Truncate(context?.Connection.RemoteIpAddress?.ToString(), 45),
            UserAgent = Truncate(context?.Request.Headers.UserAgent.ToString(), 256)
        };

        dbContext.SecurityAuditEvents.Add(auditEvent);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Security event {EventType} completed with {Outcome}; reason {ReasonCode}; correlation {CorrelationId}",
            eventType,
            outcome,
            auditEvent.ReasonCode,
            auditEvent.CorrelationId);
    }

    private static string? Truncate(string? value, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Length <= maximumLength ? value : value[..maximumLength];
    }
}
