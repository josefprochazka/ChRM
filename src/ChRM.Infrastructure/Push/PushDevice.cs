using ChRM.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Push;

/// <summary>Zařízení, na kterém si člověk zapnul oznámení. Patří k účtu, ne ke kostelu.</summary>
public sealed class PushDevice
{
    /// <summary>SHA-256 adresy – adresa sama je na klíč moc dlouhá.</summary>
    public required string Id { get; init; }

    public Guid UserId { get; set; }

    public required string Endpoint { get; init; }

    public required string P256dh { get; set; }

    public required string Auth { get; set; }

    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>Klíč, kterým se server prokazuje oznamovacím službám (VAPID). Vytvoří se sám při prvním použití, soukromá část je šifrovaná.</summary>
public sealed class PushKey
{
    public const int OnlyId = 1;

    public int Id { get; init; } = OnlyId;

    public required string PublicKey { get; set; }

    public required string PrivateKeyProtected { get; set; }
}

internal sealed class PushDeviceConfiguration : IEntityTypeConfiguration<PushDevice>
{
    public void Configure(EntityTypeBuilder<PushDevice> builder)
    {
        builder.ToTable("PushDevices");
        builder.Property(d => d.Id).HasMaxLength(64).ValueGeneratedNever();
        builder.Property(d => d.Endpoint).HasMaxLength(1000);
        builder.Property(d => d.P256dh).HasMaxLength(200);
        builder.Property(d => d.Auth).HasMaxLength(100);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PushKeyConfiguration : IEntityTypeConfiguration<PushKey>
{
    public void Configure(EntityTypeBuilder<PushKey> builder)
    {
        builder.ToTable("PushKeys");
        builder.Property(k => k.Id).ValueGeneratedNever();
        builder.Property(k => k.PublicKey).HasMaxLength(200);
        builder.Property(k => k.PrivateKeyProtected).HasMaxLength(1000);
    }
}
