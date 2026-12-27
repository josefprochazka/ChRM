using ChRM.Application.Admin;
using ChRM.Application.Churches;
using ChRM.Application.Common;
using ChRM.Application.Groups;
using ChRM.Application.Notes;
using ChRM.Application.People;
using ChRM.Application.Schedule;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Audit;
using ChRM.Domain.Groups;
using ChRM.Domain.Notes;
using ChRM.Domain.Organizations;
using ChRM.Domain.People;
using ChRM.Domain.Schedule;
using ChRM.Domain.Services;

namespace ChRM.Application.Abstractions;

// Ukázka: DI a rozhraní kvůli mockování – služby znají jen tato rozhraní, EF Core je skryté v Infrastructure.
// Čtecí metody vrací rovnou DTO (projekce v SQL), zápisové metody pracují s entitami.
// Všechny repozitáře pracují jen s daty aktuálního kostela (globální filtr).

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Spustí operaci v jedné DB transakci (včetně změn přes ASP.NET Core Identity).</summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken cancellationToken);
}

public interface IOrganizationRepository
{
    /// <summary>Aktuální kostel (sledovaný – pro změny nastavení).</summary>
    Task<Organization> GetCurrentAsync(CancellationToken cancellationToken);
}

public interface IPersonRepository
{
    Task<Person?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalizedEmail, Guid? exceptPersonId, CancellationToken cancellationToken);

    Task<Person?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<Person?> FindByUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Všichni lidé organizace (sledovaní) – pro import, v řádu stovek záznamů.</summary>
    Task<IReadOnlyList<Person>> ListAllAsync(CancellationToken cancellationToken);

    void Add(Person person);

    void SetOriginalVersion(Person person, uint version);

    Task<PagedResult<PersonListItemDto>> SearchAsync(PersonFilter filter, bool includeContact, CancellationToken cancellationToken);

    Task<PersonDetailDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonRefDto>> ListByServiceCodeAsync(string serviceCode, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetServiceCodesAsync(Guid personId, CancellationToken cancellationToken);

    /// <summary>Štítky člověka (služby, vedení, vlastní role).</summary>
    Task<IReadOnlyList<ServiceTagDto>> ListTagsAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetServiceTypeIdsAsync(Guid personId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminPersonRow>> ListForAdminAsync(CancellationToken cancellationToken);

    /// <summary>Počet adminů, kteří se opravdu můžou přihlásit (osoba má přístup a není archivovaná).</summary>
    Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken);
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

    Task<ServiceType?> GetByCodeAsync(string code, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(ServiceType serviceType);

    Task<IReadOnlyList<ServiceTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    /// <summary>Aktivní služby a vedení i s lidmi (bez odebraných).</summary>
    Task<IReadOnlyList<TeamDto>> ListTeamsAsync(CancellationToken cancellationToken);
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

public interface IRoleRequestRepository
{
    /// <summary>Čekající žádosti jednoho člověka (sledované).</summary>
    Task<IReadOnlyList<RoleRequest>> ListPendingOfAsync(Guid personId, CancellationToken cancellationToken);

    /// <summary>Čekající žádosti podle id (sledované); vyřízené a od lidí bez přístupu vynechá.</summary>
    Task<IReadOnlyList<RoleRequest>> GetPendingAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<RoleRequests.RoleRequestDto>> ListPendingAsync(CancellationToken cancellationToken);

    Task<int> CountPendingAsync(CancellationToken cancellationToken);

    void Add(RoleRequest request);

    void Remove(RoleRequest request);
}

public interface IJoinRequestRepository
{
    Task<JoinRequest?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<JoinRequestDto>> ListPendingAsync(CancellationToken cancellationToken);

    Task<int> CountPendingAsync(CancellationToken cancellationToken);
}

public interface IScheduleRepository
{
    Task<IReadOnlyList<ScheduleColumnDto>> ListColumnsAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<ScheduleColumn?> GetColumnAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Všechny sloupce (sledované) – pro změnu pořadí a import.</summary>
    Task<IReadOnlyList<ScheduleColumn>> GetColumnsAsync(CancellationToken cancellationToken);

    void AddColumn(ScheduleColumn column);

    /// <summary>Smaže sloupec i se všemi jeho buňkami.</summary>
    Task RemoveColumnAsync(ScheduleColumn column, CancellationToken cancellationToken);

    /// <summary>Den i s buňkami a lidmi (sledovaný).</summary>
    Task<ScheduleDay?> GetDayAsync(DateOnly date, CancellationToken cancellationToken);

    /// <summary>Dny v období i s buňkami (sledované) – pro import.</summary>
    Task<IReadOnlyList<ScheduleDay>> GetDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<MyBandsDto> GetMyBandsAsync(Guid personId, CancellationToken cancellationToken);

    void AddDay(ScheduleDay day);

    void RemoveDay(ScheduleDay day);

    /// <summary>Dny pro zobrazení. Má-li den zapsané písně, sloupce s písněmi se vyplní z nich.</summary>
    Task<IReadOnlyList<ScheduleDayDto>> ListDaysAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Sloupec, kam patří kapela (Vedoucí kapely).</summary>
    Task<Guid?> GetBandColumnIdAsync(CancellationToken cancellationToken);

    /// <summary>Neděle v období, na které vychází kapela podle střídání (bez těch, kde je v rozpisu něco ručně).</summary>
    Task<IReadOnlyList<BandTurnDto>> ListBandTurnsAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Dny v období, které mají zapsané písně.</summary>
    Task<IReadOnlySet<DateOnly>> ListSongDatesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);

    /// <summary>Služby člověka – i ty, kde je v rozpisu jen vedoucí jeho kapely.</summary>
    Task<IReadOnlyList<MyDutyDto>> ListDutiesAsync(Guid personId, DateOnly from, DateOnly to, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduleCandidateDto>> ListCandidatesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<UnavailabilityDto>> ListUnavailabilityAsync(DateOnly from, DateOnly to, Guid? personId, CancellationToken cancellationToken);

    Task<Unavailability?> GetUnavailabilityAsync(Guid personId, DateOnly date, CancellationToken cancellationToken);

    void AddUnavailability(Unavailability unavailability);

    void RemoveUnavailability(Unavailability unavailability);
}
