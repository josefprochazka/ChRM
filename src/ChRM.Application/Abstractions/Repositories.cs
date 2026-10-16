using ChRM.Application.Admin;
using ChRM.Application.Common;
using ChRM.Application.Groups;
using ChRM.Application.Notes;
using ChRM.Application.People;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Audit;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.People;
using ChRM.Domain.Services;

namespace ChRM.Application.Abstractions;

// Ukázka: DI a rozhraní kvůli mockování – služby znají jen tato rozhraní, EF Core je skryté v Infrastructure.
// Čtecí metody vrací rovnou DTO (projekce v SQL), zápisové metody pracují s entitami.

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Spustí operaci v jedné DB transakci (včetně změn přes ASP.NET Core Identity).</summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken);
}

public interface IPersonRepository
{
    Task<Person?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalizedEmail, Guid? exceptPersonId, CancellationToken cancellationToken);

    /// <summary>Všichni lidé organizace (sledovaní) – pro import, v řádu stovek záznamů.</summary>
    Task<IReadOnlyList<Person>> ListAllAsync(CancellationToken cancellationToken);

    void Add(Person person);

    void SetOriginalVersion(Person person, byte[] version);

    Task<PagedResult<PersonListItemDto>> SearchAsync(PersonFilter filter, bool includeContact, CancellationToken cancellationToken);

    Task<PersonDetailDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonRefDto>> ListByServiceCodeAsync(string serviceCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetServiceCodesAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminPersonRow>> ListForAdminAsync(CancellationToken cancellationToken);
}

public interface IGroupRepository
{
    Task<SmallGroup?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(SmallGroup group);

    Task<IReadOnlyList<GroupListItemDto>> ListAsync(GroupFilter filter, CancellationToken cancellationToken);

    Task<GroupDetailDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Vedoucí a stav skupinky – pro kontrolu oprávnění bez načítání celé skupinky.</summary>
    Task<GroupAccessInfo?> GetAccessInfoAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> IsActiveMemberAsync(Guid groupId, Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetLedGroupIdsAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetMemberGroupIdsAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonRefDto>> GetActiveMembersAsync(Guid groupId, CancellationToken cancellationToken);
}

public interface IAttendanceRepository
{
    Task<IReadOnlyList<AttendanceRecord>> GetForWeekAsync(Guid groupId, DateOnly weekStart, CancellationToken cancellationToken);

    void Add(AttendanceRecord record);

    Task<IReadOnlyList<AttendanceEntryDto>> GetRangeAsync(Guid groupId, DateOnly fromWeek, DateOnly toWeek, CancellationToken cancellationToken);
}

public interface IServiceTypeRepository
{
    Task<ServiceType?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(ServiceType serviceType);

    Task<IReadOnlyList<ServiceTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);
}

public interface INoteRepository
{
    Task<PersonNote?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(PersonNote note);

    void Remove(PersonNote note);

    Task<IReadOnlyList<NoteDto>> ListAsync(Guid personId, CancellationToken cancellationToken);
}

public interface ICareAssignmentRepository
{
    Task<CareAssignment?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(CareAssignment assignment);

    Task<bool> IsActiveCaregiverAsync(Guid caregiverPersonId, Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CareAssignmentDto>> ListForPersonAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonRefDto>> ListCaredPeopleAsync(Guid caregiverPersonId, CancellationToken cancellationToken);
}

public interface IAuditLog
{
    void Add(AuditLogEntry entry);

    Task<PagedResult<AuditEntryDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
}
