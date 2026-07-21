using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace GameRetrospective.Api.Models;

public sealed class ApplicationUser : IdentityUser
{
    [MaxLength(50)]
    public required string DisplayName { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }

    public ICollection<SecurityAuditEvent> SecurityAuditEvents { get; } = [];
}
