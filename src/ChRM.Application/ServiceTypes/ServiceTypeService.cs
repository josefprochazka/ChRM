using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.People;
using ChRM.Domain.Audit;
using ChRM.Domain.Services;
using FluentValidation;

namespace ChRM.Application.ServiceTypes;

public sealed record ServiceTypeDto(Guid Id, string Code, string Name, string? Description, bool IsActive, int PeopleCount, ServiceKind Kind, string Color);

/// <summary>Skupina na stránce „Role a štítky“. Bez Id = vestavěná role, kód je název role (lidé v ní plynou z jejich rolí a služeb).</summary>
public sealed record TeamDto(Guid? Id, string Code, string Name, ServiceKind Kind, string Color, IReadOnlyList<PersonRefDto> People);

public sealed record CreateServiceTypeRequest(
    string Code, string Name, string? Description, ServiceKind Kind = ServiceKind.Service, string Color = "indigo");

public sealed record UpdateServiceTypeRequest(string Name, string? Description, bool IsActive, string Color);

internal sealed class CreateServiceTypeRequestValidator : AbstractValidator<CreateServiceTypeRequest>
{
    public CreateServiceTypeRequestValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(ServiceType.CodeMaxLength)
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$").WithMessage(_ => L.T("Kód: malá písmena bez diakritiky, číslice a pomlčky (např. hudebnik).", "Code: lowercase letters without diacritics, digits and dashes (e.g. musician)."));
        RuleFor(x => x.Name).NotEmpty().MaximumLength(ServiceType.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(ServiceType.DescriptionMaxLength);
    }
}

internal sealed class UpdateServiceTypeRequestValidator : AbstractValidator<UpdateServiceTypeRequest>
{
    public UpdateServiceTypeRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(ServiceType.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(ServiceType.DescriptionMaxLength);
    }
}

public interface IServiceTypeService
{
    Task<IReadOnlyList<ServiceTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    /// <summary>„Role a štítky“: starší, vedoucí a služby i s lidmi.</summary>
    Task<IReadOnlyList<TeamDto>> ListTeamsAsync(CancellationToken cancellationToken);

    Task<ServiceTypeDto> CreateAsync(CreateServiceTypeRequest request, CancellationToken cancellationToken);

    Task<ServiceTypeDto> UpdateAsync(Guid id, UpdateServiceTypeRequest request, CancellationToken cancellationToken);
}

/// <summary>Číselník služeb – číst smí každý (filtry), spravovat jen admin.</summary>
internal sealed class ServiceTypeService(
    IServiceTypeRepository serviceTypes,
    IAuditLog auditLog,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<CreateServiceTypeRequest> createValidator,
    IValidator<UpdateServiceTypeRequest> updateValidator) : IServiceTypeService
{
    private const int MaxChurchRoles = 10;

    public Task<IReadOnlyList<ServiceTypeDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.PeopleDirectory);
        return serviceTypes.ListAsync(includeInactive && currentUser.HasPermission(Permissions.ServiceTypesManage), cancellationToken);
    }

    public async Task<IReadOnlyList<TeamDto>> ListTeamsAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.TeamsRead);
        var teams = await serviceTypes.ListTeamsAsync(cancellationToken);

        // Role první a starší v nich úplně nahoře, zbytek podle abecedy.
        // Kdo je „nečlen“, ví jen ten, kdo přiděluje role.
        return [.. teams
            .Where(t => t.Code != Domain.Access.Roles.NonMember || currentUser.HasPermission(Permissions.AccessManage))
            .OrderByDescending(t => t.Kind)
            .ThenByDescending(t => t.Code == WellKnownServices.Elder)
            .ThenByDescending(t => t.Code == WellKnownServices.Vicar)
            .ThenBy(t => t.Name, StringComparer.CurrentCulture)];
    }

    public async Task<ServiceTypeDto> CreateAsync(CreateServiceTypeRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ServiceTypesManage);
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        // Štítky jsou jen jedny: kdo nějaký má, slouží. Leadership je vyhrazené vestavěným rolím.
        var kind = request.Kind == ServiceKind.Leadership ? ServiceKind.Service : request.Kind;
        var serviceType = ServiceType.Create(request.Code, request.Name, request.Description, kind, request.Color);
        if (await serviceTypes.CodeExistsAsync(serviceType.Code, cancellationToken))
        {
            throw new ConflictException(L.T("Služba s tímto kódem už existuje.", "A service with this code already exists."));
        }

        if (request.Kind == ServiceKind.Role
            && (await serviceTypes.ListAsync(includeInactive: true, cancellationToken)).Count(s => s.Kind == ServiceKind.Role) >= MaxChurchRoles)
        {
            throw new DomainException(L.T($"Vlastních rolí může být nejvýš {MaxChurchRoles}.", $"There can be at most {MaxChurchRoles} custom roles."));
        }

        serviceTypes.Add(serviceType);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceTypeCreated, currentUser.PersonId, null, serviceType.Code, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await FindDtoAsync(serviceType.Id, cancellationToken);
    }

    public async Task<ServiceTypeDto> UpdateAsync(Guid id, UpdateServiceTypeRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.ServiceTypesManage);
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var serviceType = await serviceTypes.GetAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Služba", "Service"), id);
        serviceType.Update(request.Name, request.Description, request.Color);
        serviceType.SetActive(request.IsActive);
        auditLog.Add(AuditLogEntry.Create(AuditAction.ServiceTypeChanged, currentUser.PersonId, null, serviceType.Code, clock.Now));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await FindDtoAsync(id, cancellationToken);
    }

    private async Task<ServiceTypeDto> FindDtoAsync(Guid id, CancellationToken cancellationToken) =>
        (await serviceTypes.ListAsync(includeInactive: true, cancellationToken)).FirstOrDefault(s => s.Id == id)
        ?? throw new NotFoundException(L.T("Služba", "Service"), id);
}
