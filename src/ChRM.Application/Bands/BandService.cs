using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.ServiceTypes;
using ChRM.Domain.Bands;
using ChRM.Domain.Services;
using FluentValidation;

namespace ChRM.Application.Bands;

public sealed record BandMemberDto(Guid PersonId, string FirstName, string LastName, string? Instrument, bool IsLeader, string? ShownAs)
{
    public string? ShownAs { get; } = Domain.People.Person.FirstNickname(ShownAs);
}

public sealed record BandDto(Guid Id, string Name, string? Note, IReadOnlyList<BandMemberDto> Members);

public sealed record UpsertBandRequest(string Name, string? Note);

public sealed record SetBandMemberRequest(string? Instrument, bool IsLeader);

internal sealed class UpsertBandRequestValidator : AbstractValidator<UpsertBandRequest>
{
    public UpsertBandRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Band.NameMaxLength);
        RuleFor(x => x.Note).MaximumLength(Band.NoteMaxLength);
    }
}

internal sealed class SetBandMemberRequestValidator : AbstractValidator<SetBandMemberRequest>
{
    public SetBandMemberRequestValidator() => RuleFor(x => x.Instrument).MaximumLength(BandMember.InstrumentMaxLength);
}

public interface IBandRepository
{
    Task<Band?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(Band band);

    void Remove(Band band);

    Task<IReadOnlyList<BandDto>> ListAsync(CancellationToken cancellationToken);
}

public interface IBandService
{
    Task<IReadOnlyList<BandDto>> ListAsync(CancellationToken cancellationToken);

    Task<Guid> CreateAsync(UpsertBandRequest request, CancellationToken cancellationToken);

    Task UpdateAsync(Guid id, UpsertBandRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task SetMemberAsync(Guid bandId, Guid personId, SetBandMemberRequest request, CancellationToken cancellationToken);

    Task RemoveMemberAsync(Guid bandId, Guid personId, CancellationToken cancellationToken);
}

/// <summary>Modul Kapely: kdo hraje v které kapele a kdo ji vede. Korunka určuje vedoucího téhle kapely; když ji dá správce, přidá i roli Vedoucí kapely.</summary>
internal sealed class BandService(
    IBandRepository bands,
    IPersonRepository people,
    LeaderLabels leaderLabels,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock,
    IValidator<UpsertBandRequest> upsertValidator,
    IValidator<SetBandMemberRequest> memberValidator) : IBandService
{
    public Task<IReadOnlyList<BandDto>> ListAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsRead);
        return bands.ListAsync(cancellationToken);
    }

    public async Task<Guid> CreateAsync(UpsertBandRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsManage);
        await upsertValidator.ValidateAndThrowAsync(request, cancellationToken);
        var band = Band.Create(request.Name, request.Note, clock.Now);
        bands.Add(band);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return band.Id;
    }

    public async Task UpdateAsync(Guid id, UpsertBandRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsManage);
        await upsertValidator.ValidateAndThrowAsync(request, cancellationToken);
        var band = await LoadAsync(id, cancellationToken);
        band.Update(request.Name, request.Note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsManage);
        bands.Remove(await LoadAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task SetMemberAsync(Guid bandId, Guid personId, SetBandMemberRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsManage);
        await memberValidator.ValidateAndThrowAsync(request, cancellationToken);
        var band = await LoadAsync(bandId, cancellationToken);
        if (!await people.ExistsAsync(personId, cancellationToken))
        {
            throw new NotFoundException(L.T("Člověk", "Person"), personId);
        }

        band.SetMember(personId, request.Instrument, request.IsLeader);
        if (request.IsLeader)
        {
            await leaderLabels.AddAsync(personId, WellKnownServices.BandLeader, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveMemberAsync(Guid bandId, Guid personId, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsManage);
        var band = await LoadAsync(bandId, cancellationToken);
        band.RemoveMember(personId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<Band> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await bands.GetAsync(id, cancellationToken) ?? throw new NotFoundException(L.T("Kapela", "Band"), id);
}
