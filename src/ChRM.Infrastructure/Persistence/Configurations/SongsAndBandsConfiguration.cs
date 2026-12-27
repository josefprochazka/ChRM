using System.Text.Json;
using ChRM.Domain.Bands;
using ChRM.Domain.People;
using ChRM.Domain.Songs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class SongConfiguration : IEntityTypeConfiguration<Song>
{
    public void Configure(EntityTypeBuilder<Song> builder)
    {
        builder.ToTable("Songs");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(Song.NameMaxLength).UseCollation(ChrmCollations.Czech);
        builder.Property(s => s.NormalizedName).HasMaxLength(Song.NameMaxLength);
        builder.Property(s => s.Author).HasMaxLength(Song.AuthorMaxLength);
        builder.Property(s => s.Key).HasMaxLength(Song.KeyMaxLength);
        builder.Property(s => s.Link).HasMaxLength(Song.LinkMaxLength);
        builder.Property(s => s.Note).HasMaxLength(Song.NoteMaxLength);
        builder.Property(s => s.Lyrics).HasMaxLength(Song.LyricsMaxLength);
        builder.HasIndex(s => new { s.OrganizationId, s.NormalizedName }).IsUnique();
    }
}

internal sealed class SongPlayConfiguration : IEntityTypeConfiguration<SongPlay>
{
    public void Configure(EntityTypeBuilder<SongPlay> builder)
    {
        builder.ToTable("SongPlays");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasOne<Song>().WithMany().HasForeignKey(p => p.SongId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(p => new { p.SongId, p.PlayedOn }).IsUnique();
        builder.HasIndex(p => new { p.OrganizationId, p.PlayedOn });
    }
}

internal sealed class BandConfiguration : IEntityTypeConfiguration<Band>
{
    public void Configure(EntityTypeBuilder<Band> builder)
    {
        builder.ToTable("Bands");
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Name).HasMaxLength(Band.NameMaxLength).UseCollation(ChrmCollations.Czech);
        builder.Property(b => b.Note).HasMaxLength(Band.NoteMaxLength);
        builder.HasMany(b => b.Members).WithOne().HasForeignKey(m => m.BandId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(b => b.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class BandMemberConfiguration : IEntityTypeConfiguration<BandMember>
{
    public void Configure(EntityTypeBuilder<BandMember> builder)
    {
        builder.ToTable("BandMembers");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Instrument).HasMaxLength(BandMember.InstrumentMaxLength);
        builder.HasOne<Person>().WithMany().HasForeignKey(m => m.PersonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => new { m.BandId, m.PersonId }).IsUnique();
        builder.HasIndex(m => new { m.PersonId, m.IsLeader });
    }
}

internal sealed class BandRotationConfiguration : IEntityTypeConfiguration<BandRotation>
{
    public void Configure(EntityTypeBuilder<BandRotation> builder)
    {
        builder.ToTable("BandRotations");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Slots)
            .HasConversion(
                slots => JsonSerializer.Serialize(slots, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<List<BandSlot>>(json, JsonSerializerOptions.Default) ?? new List<BandSlot>(),
                new ValueComparer<IReadOnlyList<BandSlot>>(
                    (a, b) => a!.SequenceEqual(b!), slots => slots.Aggregate(0, (hash, slot) => HashCode.Combine(hash, slot)), slots => slots))
            .HasMaxLength(8000);
        builder.HasIndex(r => new { r.OrganizationId, r.StartsOn });
    }
}

internal sealed class BandRotationChangeConfiguration : IEntityTypeConfiguration<BandRotationChange>
{
    public void Configure(EntityTypeBuilder<BandRotationChange> builder)
    {
        builder.ToTable("BandRotationChanges");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.BandName).HasMaxLength(Band.NameMaxLength);
        builder.HasIndex(c => new { c.OrganizationId, c.Date }).IsUnique();
    }
}
