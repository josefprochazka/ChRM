using ChRM.Domain.Groups;
using ChRM.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class SmallGroupConfiguration : IEntityTypeConfiguration<SmallGroup>
{
    public void Configure(EntityTypeBuilder<SmallGroup> builder)
    {
        builder.Property(g => g.Id).ValueGeneratedNever();
        builder.Property(g => g.Name).HasMaxLength(SmallGroup.NameMaxLength).UseCollation(ChrmCollations.Czech);
        builder.Property(g => g.Description).HasMaxLength(SmallGroup.DescriptionMaxLength);
        builder.Property(g => g.MeetingDay).HasConversion<string>().HasMaxLength(10);

        // Vedoucí je obyčejný odkaz na osobu.
        builder.HasOne(g => g.Leader).WithMany().HasForeignKey(g => g.LeaderPersonId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(g => g.Memberships).WithOne().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(g => g.Memberships).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(g => g.IsArchived);
    }
}

internal sealed class GroupMembershipConfiguration : IEntityTypeConfiguration<GroupMembership>
{
    public void Configure(EntityTypeBuilder<GroupMembership> builder)
    {
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.HasOne(m => m.Person).WithMany().HasForeignKey(m => m.PersonId).OnDelete(DeleteBehavior.Restrict);

        // Člověk může být ve skupince aktivně jen jednou; historie (LeftOn) se nepočítá.
        builder.HasUniqueIndexWhere("ActiveFlag", "`LeftOn` IS NULL", nameof(GroupMembership.GroupId), nameof(GroupMembership.PersonId));
        builder.HasIndex(m => m.PersonId);

        builder.Ignore(m => m.IsActive);
    }
}

internal sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("Attendance");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.HasOne<SmallGroup>().WithMany().HasForeignKey(a => a.GroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Person>().WithMany().HasForeignKey(a => a.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Person>().WithMany().HasForeignKey(a => a.RecordedByPersonId).OnDelete(DeleteBehavior.Restrict);

        // Jeden záznam na osobu, skupinku a týden → ukládání docházky je upsert.
        builder.HasIndex(a => new { a.GroupId, a.WeekStart, a.PersonId }).IsUnique();
        builder.HasIndex(a => a.PersonId);
    }
}
