using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Domain.Services;
using ChRM.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ChRM.Infrastructure.Persistence.Configurations;

internal sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Name).HasMaxLength(Organization.NameMaxLength);
    }
}

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.FirstName).HasMaxLength(Person.NameMaxLength).UseCollation(ChrmCollations.CzechCaseAccentInsensitive);
        builder.Property(p => p.LastName).HasMaxLength(Person.NameMaxLength).UseCollation(ChrmCollations.CzechCaseAccentInsensitive);
        builder.Property(p => p.Email).HasMaxLength(Person.EmailMaxLength);
        builder.Property(p => p.NormalizedEmail).HasMaxLength(Person.EmailMaxLength);
        builder.Property(p => p.MembershipStatus).HasConversion<string>().HasMaxLength(20);

        // Ukázka: optimistická souběžnost – SQL Server rowversion se mění při každém UPDATE.
        builder.Property(p => p.RowVersion).IsRowVersion();

        // E-mail je unikátní v rámci společenství (ne globálně) – filtrovaný index ignoruje lidi bez e-mailu.
        builder.HasIndex(p => new { p.OrganizationId, p.NormalizedEmail })
            .IsUnique()
            .HasFilter("[NormalizedEmail] IS NOT NULL");
        builder.HasIndex(p => new { p.OrganizationId, p.LastName, p.FirstName });

        builder.HasMany(p => p.Services).WithOne().HasForeignKey(s => s.PersonId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Services).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(p => p.IsArchived);
        builder.Ignore(p => p.FullName);
    }
}

internal sealed class ServiceTypeConfiguration : IEntityTypeConfiguration<ServiceType>
{
    public void Configure(EntityTypeBuilder<ServiceType> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Code).HasMaxLength(ServiceType.CodeMaxLength);
        builder.Property(s => s.Name).HasMaxLength(ServiceType.NameMaxLength);
        builder.Property(s => s.Description).HasMaxLength(ServiceType.DescriptionMaxLength);
        builder.HasIndex(s => new { s.OrganizationId, s.Code }).IsUnique();
    }
}

// Ukázka: EF Core many-to-many s vlastní join entitou (složený klíč + datum přiřazení).
internal sealed class PersonServiceConfiguration : IEntityTypeConfiguration<PersonService>
{
    public void Configure(EntityTypeBuilder<PersonService> builder)
    {
        builder.HasKey(s => new { s.PersonId, s.ServiceTypeId });
        builder.HasOne(s => s.ServiceType).WithMany().HasForeignKey(s => s.ServiceTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Person>().WithMany().HasForeignKey(s => s.AssignedByPersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => s.ServiceTypeId);
    }
}

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.HasIndex(u => u.PersonId).IsUnique();
        builder.HasIndex(u => u.OrganizationId);
        builder.HasOne<Person>().WithOne().HasForeignKey<AppUser>(u => u.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Organization>().WithMany().HasForeignKey(u => u.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}
