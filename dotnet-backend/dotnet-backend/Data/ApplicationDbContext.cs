using GameRetrospective.Api.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.Text.Json;

namespace GameRetrospective.Api.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<SecurityAuditEvent> SecurityAuditEvents => Set<SecurityAuditEvent>();

    public DbSet<LoginThrottle> LoginThrottles => Set<LoginThrottle>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(item => item.DisplayName).HasMaxLength(50).IsRequired();
            user.Property(item => item.CreatedAtUtc).HasPrecision(7);
            user.Property(item => item.UpdatedAtUtc).HasPrecision(7);
            user.HasIndex(item => item.NormalizedEmail)
                .IsUnique()
                .HasFilter("[NormalizedEmail] IS NOT NULL");
        });

        builder.Entity<SecurityAuditEvent>(audit =>
        {
            audit.Property(item => item.EventType).HasConversion<string>().HasMaxLength(40);
            audit.Property(item => item.Outcome).HasConversion<string>().HasMaxLength(16);
            audit.Property(item => item.OccurredAtUtc).HasPrecision(7);
            audit.HasIndex(item => item.OccurredAtUtc);
            audit.HasIndex(item => item.UserId);
            audit.HasIndex(item => new { item.EventType, item.OccurredAtUtc });
            audit.HasOne(item => item.User)
                .WithMany(user => user.SecurityAuditEvents)
                .HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        var timestampComparer = new ValueComparer<List<DateTimeOffset>>(
            (left, right) => left != null && right != null && left.SequenceEqual(right),
            value => value.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
            value => value.ToList());

        builder.Entity<LoginThrottle>(throttle =>
        {
            throttle.HasKey(item => item.IdentifierHash);
            throttle.Property(item => item.IdentifierHash).HasMaxLength(64);
            throttle.Property(item => item.WindowStartedAtUtc).HasPrecision(7);
            throttle.Property(item => item.FailureTimestampsUtc)
                .HasConversion(
                    value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
                    value => JsonSerializer.Deserialize<List<DateTimeOffset>>(value, (JsonSerializerOptions?)null) ?? new())
                .HasColumnType("nvarchar(max)")
                .Metadata.SetValueComparer(timestampComparer);
            throttle.Property(item => item.BlockedUntilUtc).HasPrecision(7);
            throttle.Property(item => item.UpdatedAtUtc).HasPrecision(7);
            throttle.Property(item => item.Version).IsRowVersion();
            throttle.HasIndex(item => item.UpdatedAtUtc);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectAuditMutations();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        RejectAuditMutations();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void RejectAuditMutations()
    {
        if (ChangeTracker.Entries<SecurityAuditEvent>()
            .Any(entry => entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Security audit events are append-only.");
        }
    }
}
