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
        builder.Property(o => o.Name).HasMaxLength(Organization.NameMaxLength).UseCollation(ChrmCollations.Czech);
        builder.Property(o => o.City).HasMaxLength(Organization.CityMaxLength);
        builder.Property(o => o.InviteCode).HasMaxLength(Organization.InviteCodeLength);
        builder.HasIndex(o => o.InviteCode).IsUnique();
        builder.HasIndex(o => o.CreatedByUserId);
        builder.Property(o => o.Modules).HasStringListConversion();
        builder.Property(o => o.CustomRolePermissions).HasStringListMapConversion(8000);
        builder.Ignore(o => o.IsBlocked);
    }
}

internal sealed class JoinRequestConfiguration : IEntityTypeConfiguration<JoinRequest>
{
    public void Configure(EntityTypeBuilder<JoinRequest> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.FirstName).HasMaxLength(Person.NameMaxLength);
        builder.Property(r => r.LastName).HasMaxLength(Person.NameMaxLength);
        builder.Property(r => r.Email).HasMaxLength(Person.EmailMaxLength);
        builder.Property(r => r.Message).HasMaxLength(JoinRequest.MessageMaxLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);

        // Jeden účet může mít v kostele nejvýš jednu nevyřízenou žádost.
        builder.HasUniqueIndexWhere("PendingFlag", "`Status` = 'Pending'", nameof(JoinRequest.OrganizationId), nameof(JoinRequest.UserId));
    }
}

internal sealed class RoleRequestConfiguration : IEntityTypeConfiguration<RoleRequest>
{
    public void Configure(EntityTypeBuilder<RoleRequest> builder)
    {
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Code).HasMaxLength(ServiceType.CodeMaxLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasOne<Person>().WithMany().HasForeignKey(r => r.PersonId).OnDelete(DeleteBehavior.Cascade);

        // O jednu věc se dá najednou žádat jen jednou.
        builder.HasUniqueIndexWhere("PendingFlag", "`Status` = 'Pending'", nameof(RoleRequest.OrganizationId), nameof(RoleRequest.PersonId), nameof(RoleRequest.Code));
    }
}

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.FirstName).HasMaxLength(Person.NameMaxLength).UseCollation(ChrmCollations.Czech);
        builder.Property(p => p.LastName).HasMaxLength(Person.NameMaxLength).UseCollation(ChrmCollations.Czech);
        builder.Property(p => p.Nickname).HasMaxLength(Person.NicknameMaxLength);
        builder.Ignore(p => p.Nicknames);
        builder.Property(p => p.Email).HasMaxLength(Person.EmailMaxLength);
        builder.Property(p => p.NormalizedEmail).HasMaxLength(Person.EmailMaxLength);
        builder.Property(p => p.Phone).HasMaxLength(Person.PhoneMaxLength);
        builder.Property(p => p.MembershipStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.CalendarToken).HasMaxLength(Person.CalendarTokenLength);

        // Role v kostele jako seznam textů (v MySQL sloupec s JSON polem) – žádná další tabulka.
        builder.Property(p => p.Roles).HasStringListConversion();

        // Ukázka: optimistická souběžnost – verzi zvedá ChrmDbContext při každé změně osoby, EF ji hlídá v UPDATE … WHERE.
        builder.Property(p => p.Version).IsConcurrencyToken();

        // E-mail je unikátní v rámci kostela (ne globálně) – filtrovaný index ignoruje lidi bez e-mailu.
        builder.HasIndex(p => new { p.OrganizationId, p.NormalizedEmail })
            .IsUnique(); // MySQL v unikátním indexu NULL hodnoty neporovnává → lidi bez e-mailu nevadí.

        // Jeden účet = nejvýš jedna osoba v kostele.
        builder.HasIndex(p => new { p.OrganizationId, p.UserId })
            .IsUnique();
        builder.HasIndex(p => p.UserId);
        builder.HasIndex(p => p.NormalizedEmail);
        builder.HasIndex(p => p.CalendarToken).IsUnique();
        builder.HasIndex(p => new { p.OrganizationId, p.LastName, p.FirstName });

        // Smazání účtu (GDPR) jen odpojí osobu – data kostela zůstanou.
        builder.HasOne<AppUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.SetNull);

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
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Color).HasMaxLength(20);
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
        builder.Property(u => u.FirstName).HasMaxLength(Person.NameMaxLength);
        builder.Property(u => u.LastName).HasMaxLength(Person.NameMaxLength);
        builder.Property(u => u.Language).HasMaxLength(5);
        builder.Property(u => u.AiKeyProtected).HasMaxLength(2000);
        builder.Property(u => u.AiKeyProvider).HasMaxLength(20);
        builder.Property(u => u.AiKeyHint).HasMaxLength(20);
        builder.HasOne<Organization>().WithMany().HasForeignKey(u => u.CurrentOrganizationId).OnDelete(DeleteBehavior.SetNull);
    }
}
