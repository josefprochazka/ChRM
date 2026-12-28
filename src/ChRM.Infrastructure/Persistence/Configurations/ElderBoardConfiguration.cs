using System.Text.Json;
using ChRM.Domain.Elders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class ElderMeetingConfiguration : IEntityTypeConfiguration<ElderMeeting>
{
    public void Configure(EntityTypeBuilder<ElderMeeting> builder)
    {
        builder.ToTable("ElderMeetings");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.HasIndex(m => new { m.OrganizationId, m.Date }).IsUnique();
    }
}

internal sealed class ElderAgendaItemConfiguration : IEntityTypeConfiguration<ElderAgendaItem>
{
    public void Configure(EntityTypeBuilder<ElderAgendaItem> builder)
    {
        builder.ToTable("ElderAgendaItems");
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Topic).HasMaxLength(ElderAgendaItem.TopicMaxLength);
        builder.Property(i => i.Who).AsElderWho();
        builder.Property(i => i.Comment).HasColumnType("longtext");
        builder.Property(i => i.Decision).HasColumnType("longtext");
        builder.Property(i => i.ImportKey).HasColumnType("longtext");
        builder.HasOne<ElderMeeting>().WithMany().HasForeignKey(i => i.MeetingId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ElderCaseConfiguration : IEntityTypeConfiguration<ElderCase>
{
    public void Configure(EntityTypeBuilder<ElderCase> builder)
    {
        builder.ToTable("ElderCases");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Subject).AsElderWho();
        builder.Property(c => c.Responsible).AsElderWho();
        builder.Property(c => c.Step1).AsElderWho();
        builder.Property(c => c.Step2).AsElderWho();
        builder.Property(c => c.Step3).AsElderWho();
        builder.Property(c => c.Note).HasColumnType("longtext");
        builder.Property(c => c.ImportKey).HasColumnType("longtext");
    }
}

internal sealed class ElderTaskConfiguration : IEntityTypeConfiguration<ElderTask>
{
    public void Configure(EntityTypeBuilder<ElderTask> builder)
    {
        builder.ToTable("ElderTasks");
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Who).AsElderWho();
        builder.Property(t => t.Text).HasColumnType("longtext");
        builder.Property(t => t.Note).HasColumnType("longtext");
        builder.Property(t => t.ImportKey).HasColumnType("longtext");
        builder.HasIndex(t => new { t.OrganizationId, t.Date });
    }
}

internal static class ElderWhoConversion
{
    private static readonly ValueComparer<ElderWho> Comparer = new((a, b) => Equals(a, b), who => who.GetHashCode(), who => who);

    /// <summary>„Kdo“ jako JSON v jednom sloupci – bez cizího klíče na osobu.</summary>
    public static void AsElderWho(this PropertyBuilder<ElderWho> property) =>
        property.HasColumnType("longtext").HasConversion(who => ToJson(who), json => FromJson(json), Comparer);

    private static string ToJson(ElderWho who) => JsonSerializer.Serialize(who, JsonSerializerOptions.Default);

    private static ElderWho FromJson(string json) => JsonSerializer.Deserialize<ElderWho>(json, JsonSerializerOptions.Default) ?? ElderWho.Nobody;
}