using ChRM.Application.Abstractions;
using ChRM.Application.Admin;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Domain.Audit;
using ChRM.Domain.Common;
using ChRM.Domain.People;
using FluentValidation;

namespace ChRM.Application.People;

public interface IPeopleService
{
    Task<PagedResult<PersonListItemDto>> SearchAsync(PersonFilter filter, CancellationToken cancellationToken);

    Task<PersonDetailDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<PersonDetailDto> CreateAsync(CreatePersonRequest request, CancellationToken cancellationToken);

    Task<PersonDetailDto> UpdateAsync(Guid id, UpdatePersonRequest request, CancellationToken cancellationToken);

    Task ArchiveAsync(Guid id, CancellationToken cancellationToken);

    Task RestoreAsync(Guid id, CancellationToken cancellationToken);

    Task<PersonDetailDto> AssignServiceAsync(Guid personId, AssignServiceRequest request, CancellationToken cancellationToken);

    Task<PersonDetailDto> RemoveServiceAsync(Guid personId, Guid serviceTypeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PersonRefDto>> ListByServiceAsync(string serviceCode, CancellationToken cancellationToken);
}

internal sealed class PeopleService(
    IPersonRepository people,
    IServiceTypeRepository serviceTypes,
    IAccountService accounts,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<PersonFilter> filterValidator,
    IValidator<CreatePersonRequest> createValidator,
    IValidator<UpdatePersonRequest> updateValidator,
    IValidator<AssignServiceRequest> assignServiceValidator) : IPeopleService
{
    public async Task<PagedResult<PersonListItemDto>> SearchAsync(PersonFilter filter, CancellationToken cancellationToken)
    {
        await filterValidator.ValidateAndThrowAsync(filter, cancellationToken);
        currentUser.EnsurePermission(Permissions.PeopleDirectory);

        var canSeeDetails = currentUser.HasPermission(Permissions.PeopleDetails);
        if (filter.UsesDetailFilters && !canSeeDetails)
        {
            throw new ForbiddenAccessException("Pokročilé filtry jsou jen pro vedoucí a adminy.");
        }

        if (filter.IncludeArchived && !currentUser.HasPermission(Permissions.PeopleManage))
        {
            filter = filter with { IncludeArchived = false };
        }

        // Ukázka: filtrování přímo v SQL dotazu – bez práva na detail se e-mail z databáze vůbec nenačte.
        return await people.SearchAsync(filter, includeContact: canSeeDetails, cancellationToken);
    }

    public async Task<PersonDetailDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleDetails);
        return await people.GetDetailAsync(id, cancellationToken) ?? throw new NotFoundException("Člověk", id);
    }

    public async Task<PersonDetailDto> CreateAsync(CreatePersonRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleManage);
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);
        await EnsureEmailIsFreeAsync(request.Email, exceptPersonId: null, cancellationToken);

        var person = Person.Create(
            request.FirstName, request.LastName, request.Email, request.MembershipStatus, request.FirstVisitOn, clock.Now);
        people.Add(person);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(person.Id, cancellationToken);
    }

    public async Task<PersonDetailDto> UpdateAsync(Guid id, UpdatePersonRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleManage);
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var person = await LoadAsync(id, cancellationToken);
        await EnsureEmailIsFreeAsync(request.Email, exceptPersonId: id, cancellationToken);

        // Ukázka: optimistická souběžnost – EF porovná RowVersion, při souběžné změně vyhodí výjimku (→ 409).
        people.SetOriginalVersion(person, DecodeVersion(request.Version));
        person.Update(request.FirstName, request.LastName, request.Email, request.MembershipStatus, request.FirstVisitOn, clock.Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleManage);
        var person = await LoadAsync(id, cancellationToken);
        if (person.IsArchived)
        {
            return;
        }

        await LastAdminGuard.EnsureNotLastAdminAsync(accounts, id, cancellationToken);

        await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            person.Archive(clock.Now);
            auditLog.Add(AuditLogEntry.Create(AuditAction.PersonArchived, currentUser.PersonId, id, null, clock.Now));
            await unitOfWork.SaveChangesAsync(ct);

            // Odebrání člověka okamžitě zruší jeho přihlášení.
            await accounts.InvalidateSessionsAsync(id, ct);
        }, cancellationToken);
    }

    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleManage);
        var person = await LoadAsync(id, cancellationToken);
        if (!person.IsArchived)
        {
            return;
        }

        person.Restore(clock.Now);
        auditLog.Add(AuditLogEntry.Create(AuditAction.PersonRestored, currentUser.PersonId, id, null, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<PersonDetailDto> AssignServiceAsync(Guid personId, AssignServiceRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleManage);
        await assignServiceValidator.ValidateAndThrowAsync(request, cancellationToken);

        var person = await LoadAsync(personId, cancellationToken);
        var serviceType = await serviceTypes.GetAsync(request.ServiceTypeId, cancellationToken)
            ?? throw new NotFoundException("Služba", request.ServiceTypeId);

        person.AssignService(serviceType, request.AssignedOn ?? clock.Today, currentUser.PersonId);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceAssigned, currentUser.PersonId, personId, serviceType.Code, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(personId, cancellationToken);
    }

    public async Task<PersonDetailDto> RemoveServiceAsync(Guid personId, Guid serviceTypeId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleManage);
        var person = await LoadAsync(personId, cancellationToken);
        var serviceType = await serviceTypes.GetAsync(serviceTypeId, cancellationToken)
            ?? throw new NotFoundException("Služba", serviceTypeId);

        person.RemoveService(serviceTypeId);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceRemoved, currentUser.PersonId, personId, serviceType.Code, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(personId, cancellationToken);
    }

    /// <summary>Lidé s danou službou – oprávnění ke službě hlídá policy na endpointu.</summary>
    public Task<IReadOnlyList<PersonRefDto>> ListByServiceAsync(string serviceCode, CancellationToken cancellationToken) =>
        people.ListByServiceCodeAsync(serviceCode, cancellationToken);

    private async Task<Person> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await people.GetAsync(id, cancellationToken) ?? throw new NotFoundException("Člověk", id);

    private async Task EnsureEmailIsFreeAsync(string? email, Guid? exceptPersonId, CancellationToken cancellationToken)
    {
        var normalized = Person.NormalizeEmail(email);
        if (normalized is not null && await people.EmailExistsAsync(normalized, exceptPersonId, cancellationToken))
        {
            throw new ConflictException("Člověk s tímto e-mailem už v seznamu je.");
        }
    }

    private static byte[] DecodeVersion(string version)
    {
        try
        {
            return Convert.FromBase64String(version);
        }
        catch (FormatException)
        {
            throw new DomainException("Neplatná verze záznamu.");
        }
    }
}
