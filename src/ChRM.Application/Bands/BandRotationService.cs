using ChRM.Application.Abstractions;
using ChRM.Application.Authorization;
using ChRM.Application.Common;
using ChRM.Application.Schedule;
using ChRM.Domain.Bands;

namespace ChRM.Application.Bands;

public sealed record RotationBandDto(Guid Id, string Name);

public sealed record RotationDayDto(DateOnly Date, Guid BandId, string BandName);

/// <summary>Poslední nastavené střídání a neděle, které podle něj vycházejí (bez těch, kde je v rozpisu něco ručně).</summary>
public sealed record BandRotationDto(DateOnly? StartsOn, IReadOnlyList<RotationBandDto> Bands, IReadOnlyList<RotationDayDto> Upcoming);

public sealed record SetBandRotationRequest(DateOnly StartsOn, IReadOnlyList<Guid> BandIds);

public sealed record SwapBandsRequest(DateOnly Date, DateOnly OtherDate);

public interface IBandRotationRepository
{
    Task<BandPlan> GetPlanAsync(CancellationToken cancellationToken);

    void Add(BandRotation rotation);

    /// <summary>Zruší střídání, která začínají v tento den nebo později, i prohozené neděle od tohoto dne.</summary>
    Task RemoveFromAsync(DateOnly date, CancellationToken cancellationToken);

    /// <summary>Určí jinou kapelu na danou neděli; null = zpátky podle pořadí.</summary>
    Task SetChangeAsync(DateOnly date, BandSlot? band, CancellationToken cancellationToken);
}

public interface IBandRotationService
{
    Task<BandRotationDto> GetAsync(CancellationToken cancellationToken);

    Task<BandRotationDto> SetAsync(SetBandRotationRequest request, CancellationToken cancellationToken);

    Task<BandRotationDto> SwapAsync(SwapBandsRequest request, CancellationToken cancellationToken);
}

/// <summary>Střídání kapel v rozpisu: nastavuje ho, kdo spravuje kapely; prohodit dvě neděle smí i hudebník.</summary>
internal sealed class BandRotationService(
    IBandRotationRepository rotations,
    IBandRepository bands,
    IScheduleRepository schedule,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IAppClock clock) : IBandRotationService
{
    private const int UpcomingWeeks = 26;

    /// <summary>Nejdál, kam jde začátek střídání naplánovat.</summary>
    internal const int MaxStartWeeks = 52;

    public async Task<BandRotationDto> GetAsync(CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsRead);
        var latest = (await rotations.GetPlanAsync(cancellationToken)).Latest;
        var names = (await bands.ListAsync(cancellationToken)).ToDictionary(b => b.Id, b => b.Name);
        var turns = await schedule.ListBandTurnsAsync(clock.Today, clock.Today.AddDays(7 * UpcomingWeeks), cancellationToken);
        return new BandRotationDto(
            latest?.StartsOn,
            [.. (latest?.Slots ?? []).Select(s => new RotationBandDto(s.BandId, names.GetValueOrDefault(s.BandId, s.Name)))],
            [.. turns.Select(t => new RotationDayDto(t.Date, t.BandId, t.BandName))]);
    }

    public async Task<BandRotationDto> SetAsync(SetBandRotationRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsManage);
        ArgumentNullException.ThrowIfNull(request);
        if (request.StartsOn < clock.Today || request.StartsOn > clock.Today.AddDays(7 * MaxStartWeeks))
        {
            throw new DomainException(L.T("Střídání může začít nejdřív dnes a nejpozději za rok.", "The rotation can start today at the earliest and within a year."));
        }

        var names = (await bands.ListAsync(cancellationToken)).ToDictionary(b => b.Id, b => b.Name);
        var slots = (request.BandIds ?? [])
            .Select(id => new BandSlot(id, names.GetValueOrDefault(id) ?? throw new NotFoundException(L.T("Kapela", "Band"), id)))
            .ToList();
        var rotation = BandRotation.Create(request.StartsOn, slots);
        await rotations.RemoveFromAsync(request.StartsOn, cancellationToken);
        rotations.Add(rotation);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);
    }

    public async Task<BandRotationDto> SwapAsync(SwapBandsRequest request, CancellationToken cancellationToken)
    {
        currentUser.EnsurePermission(Permissions.BandsSwap);
        ArgumentNullException.ThrowIfNull(request);
        var (first, second) = request.Date < request.OtherDate ? (request.Date, request.OtherDate) : (request.OtherDate, request.Date);
        if (first < clock.Today || second > clock.Today.AddDays(7 * UpcomingWeeks))
        {
            throw new DomainException(L.T("Prohodit jdou jen nadcházející neděle.", "Only upcoming Sundays can be swapped."));
        }

        var turns = await schedule.ListBandTurnsAsync(first, second, cancellationToken);
        if (turns.FirstOrDefault(t => t.Date == first) is not { } a || turns.FirstOrDefault(t => t.Date == second) is not { } b)
        {
            throw new DomainException(L.T(
                "Prohodit jdou jen neděle, které mají kapelu podle střídání.", "Only Sundays with a band from the rotation can be swapped."));
        }

        if (a.BandId == b.BandId)
        {
            throw new DomainException(L.T("Obě neděle má stejná kapela.", "Both Sundays belong to the same band."));
        }

        var plan = await rotations.GetPlanAsync(cancellationToken);
        await MoveAsync(first, new BandSlot(b.BandId, b.BandName));
        await MoveAsync(second, new BandSlot(a.BandId, a.BandName));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await GetAsync(cancellationToken);

        // Když kapela po prohození sedí na pořadí, výjimka není potřeba.
        Task MoveAsync(DateOnly date, BandSlot band) =>
            rotations.SetChangeAsync(date, plan.Regular(date)?.BandId == band.BandId ? null : band, cancellationToken);
    }
}
