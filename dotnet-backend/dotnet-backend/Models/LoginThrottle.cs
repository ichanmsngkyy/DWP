namespace GameRetrospective.Api.Models;

public sealed class LoginThrottle
{
    public required string IdentifierHash { get; set; }

    public DateTimeOffset WindowStartedAtUtc { get; set; }

    public List<DateTimeOffset> FailureTimestampsUtc { get; set; } = [];

    public DateTimeOffset? BlockedUntilUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public byte[] Version { get; set; } = [];
}
