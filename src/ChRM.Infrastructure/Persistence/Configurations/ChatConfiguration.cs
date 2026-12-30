using ChRM.Domain.Chat;
using ChRM.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.ToTable("ChatMessages");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Body).HasMaxLength(ChatMessage.BodyMaxLength);
        builder.Property(m => m.Passages).HasMaxLength(ChatMessage.PassagesMaxLength);
        builder.Property(m => m.Translation).HasMaxLength(20);
        // Do 4000 znaků textu se vejde nejvýš sto označení po 39 znacích.
        builder.Property(m => m.Mentions).HasMaxLength(4000);
        builder.HasOne<Person>().WithMany().HasForeignKey(m => m.AuthorPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.OrganizationId, m.CreatedAt });
    }
}
