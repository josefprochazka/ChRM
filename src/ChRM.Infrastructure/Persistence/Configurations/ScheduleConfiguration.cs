using ChRM.Domain.People;
using ChRM.Domain.Schedule;
using ChRM.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class ScheduleColumnConfiguration : IEntityTypeConfiguration<ScheduleColumn>
{
    public void Configure(EntityTypeBuilder<ScheduleColumn> builder)
    {
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(ScheduleColumn.NameMaxLength);
        builder.Property(c => c.Hint).HasMaxLength(ScheduleColumn.HintMaxLength);
        builder.Property(c => c.Color).HasMaxLength(20);
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.SongSlot).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<ServiceType>().WithMany().HasForeignKey(c => c.ServiceTypeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<ServiceType>().WithMany().HasForeignKey(c => c.SecondServiceTypeId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(c => new { c.OrganizationId, c.SortOrder });
    }
}

internal sealed class ScheduleDayConfiguration : IEntityTypeConfiguration<ScheduleDay>
{
    public void Configure(EntityTypeBuilder<ScheduleDay> builder)
    {
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Title).HasMaxLength(ScheduleDay.TitleMaxLength);
        builder.Property(d => d.Note).HasMaxLength(ScheduleDay.NoteMaxLength);
        builder.HasIndex(d => new { d.OrganizationId, d.Date }).IsUnique();

        builder.HasMany(d => d.Entries).WithOne().HasForeignKey(e => e.DayId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(d => d.Entries).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class ScheduleEntryConfiguration : IEntityTypeConfiguration<ScheduleEntry>
{
    public void Configure(EntityTypeBuilder<ScheduleEntry> builder)
    {
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Text).HasMaxLength(ScheduleEntry.TextMaxLength);
        builder.Property(e => e.ImportedText).HasMaxLength(ScheduleEntry.TextMaxLength);
        builder.HasOne<ScheduleColumn>().WithMany().HasForeignKey(e => e.ColumnId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(e => new { e.DayId, e.ColumnId }).IsUnique();
        builder.HasIndex(e => e.ColumnId);

        builder.HasMany(e => e.People).WithOne().HasForeignKey(p => p.EntryId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(e => e.People).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(e => e.IsEmpty);
    }
}

internal sealed class ScheduleEntryPersonConfiguration : IEntityTypeConfiguration<ScheduleEntryPerson>
{
    public void Configure(EntityTypeBuilder<ScheduleEntryPerson> builder)
    {
        builder.ToTable("ScheduleEntryPeople");
        builder.HasKey(p => new { p.EntryId, p.PersonId });
        builder.HasOne(p => p.Person).WithMany().HasForeignKey(p => p.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.PersonId);
    }
}

internal sealed class UnavailabilityConfiguration : IEntityTypeConfiguration<Unavailability>
{
    public void Configure(EntityTypeBuilder<Unavailability> builder)
    {
        builder.ToTable("Unavailability");
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Note).HasMaxLength(Unavailability.NoteMaxLength);
        builder.HasOne<Person>().WithMany().HasForeignKey(u => u.PersonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(u => new { u.PersonId, u.Date }).IsUnique();
        builder.HasIndex(u => new { u.OrganizationId, u.Date });
    }
}
