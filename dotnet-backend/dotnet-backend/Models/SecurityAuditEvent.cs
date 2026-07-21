using System.ComponentModel.DataAnnotations;

namespace GameRetrospective.Api.Models;

public enum SecurityAuditEventType
{
    RegistrationSucceeded,
    RegistrationFailed,
    LoginSucceeded,
    LoginFailed,
    LoginBlocked,
    LogoutSucceeded,
    PasswordChangeSucceeded,
    PasswordChangeFailed,
    SessionsInvalidated,
    RoleAssigned,
    RoleChanged
}

public enum SecurityAuditOutcome
{
    Succeeded,
    Failed,
    Blocked
}

public enum SecurityAuditReasonCode
{
    DuplicateEmail,
    InvalidCredentials,
    UserInactive,
    LoginThrottled,
    InvalidCurrentPassword,
    PasswordUnchanged,
    PasswordPolicyFailed,
    RoleAssignmentFailed,
    UnexpectedError
}

public sealed class SecurityAuditEvent
{
    public long Id { get; set; }

    public string? UserId { get; set; }

    public ApplicationUser? User { get; set; }

    public SecurityAuditEventType EventType { get; set; }

    public SecurityAuditOutcome Outcome { get; set; }

    [MaxLength(64)]
    public string? ReasonCode { get; set; }

    public DateTimeOffset OccurredAtUtc { get; set; }

    [MaxLength(100)]
    public required string CorrelationId { get; set; }

    [MaxLength(45)]
    public string? RemoteAddress { get; set; }

    [MaxLength(256)]
    public string? UserAgent { get; set; }
}
