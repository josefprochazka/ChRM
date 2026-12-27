using ChRM.Domain.Elders;
using ChRM.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class ElderNoteConfiguration : IEntityTypeConfiguration<ElderNote>
{
    public void Configure(EntityTypeBuilder<ElderNote> builder)
    {
        builder.ToTable("ElderNotes");
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Title).HasMaxLength(ElderNote.TitleMaxLength);
        builder.Property(n => n.Body).HasMaxLength(ElderNote.BodyMaxLength).HasColumnType("longtext");
        builder.Property(n => n.Revision).IsConcurrencyToken();
        builder.HasOne<Person>().WithMany().HasForeignKey(n => n.AuthorPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(n => new { n.OrganizationId, n.MeetingOn });
    }
}
