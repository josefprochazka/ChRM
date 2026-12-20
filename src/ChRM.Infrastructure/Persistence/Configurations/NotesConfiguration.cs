using ChRM.Domain.Audit;
using ChRM.Domain.Notes;
using ChRM.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class PersonNoteConfiguration : IEntityTypeConfiguration<PersonNote>
{
    public void Configure(EntityTypeBuilder<PersonNote> builder)
    {
        builder.ToTable("Notes");
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Text).HasMaxLength(PersonNote.TextMaxLength);
        builder.HasOne<Person>().WithMany().HasForeignKey(n => n.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Person>().WithMany().HasForeignKey(n => n.AuthorPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(n => new { n.PersonId, n.CreatedAt });
    }
}

internal sealed class CareAssignmentConfiguration : IEntityTypeConfiguration<CareAssignment>
{
    public void Configure(EntityTypeBuilder<CareAssignment> builder)
    {
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.HasOne<Person>().WithMany().HasForeignKey(c => c.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Caregiver).WithMany().HasForeignKey(c => c.CaregiverPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasUniqueIndexWhere("ActiveFlag", "`EndedOn` IS NULL", nameof(CareAssignment.PersonId), nameof(CareAssignment.CaregiverPersonId));
        builder.HasIndex(c => c.CaregiverPersonId);
        builder.Ignore(c => c.IsActive);
    }
}

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        // Bez cizích klíčů na osoby – auditní záznam musí přežít i výmaz osoby (GDPR).
        builder.ToTable("AuditLog");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Action).HasConversion<string>().HasMaxLength(50);
        builder.Property(a => a.Details).HasMaxLength(AuditLogEntry.DetailsMaxLength);
        builder.HasIndex(a => a.OccurredAt);
    }
}
