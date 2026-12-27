using ChRM.Domain.Forum;
using ChRM.Domain.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class ForumTopicConfiguration : IEntityTypeConfiguration<ForumTopic>
{
    public void Configure(EntityTypeBuilder<ForumTopic> builder)
    {
        builder.ToTable("ForumTopics");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Title).HasMaxLength(ForumTopic.TitleMaxLength);
        builder.Property(t => t.Body).HasMaxLength(ForumTopic.BodyMaxLength);
        builder.HasOne<Person>().WithMany().HasForeignKey(t => t.AuthorPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => new { t.OrganizationId, t.LastActivityAt });
    }
}

internal sealed class ForumReplyConfiguration : IEntityTypeConfiguration<ForumReply>
{
    public void Configure(EntityTypeBuilder<ForumReply> builder)
    {
        builder.ToTable("ForumReplies");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Body).HasMaxLength(ForumTopic.BodyMaxLength);
        builder.HasOne<ForumTopic>().WithMany().HasForeignKey(r => r.TopicId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(r => r.AuthorPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.TopicId, r.CreatedAt });
    }
}
