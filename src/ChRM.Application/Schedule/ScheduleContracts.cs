using ChRM.Application.People;
using ChRM.Domain.Schedule;
using FluentValidation;

namespace ChRM.Application.Schedule;

public sealed record ScheduleColumnDto(
    Guid Id,
    string Name,
    string? Hint,
    string Color,
    ScheduleColumnKind Kind,
    int SortOrder,
    Guid? ServiceTypeId,
    string? ServiceTypeName,
    bool AllowSelfSignup,
    bool IsActive,
    int EntryCount,
    ScheduleSongSlot? SongSlot,
    Guid? SecondServiceTypeId,
    string? SecondServiceTypeName,
    bool AllowOthers);

/// <summary>Píseň v buňce nebo ve výběru do buňky.</summary>
/// <param name="IsBanned">Nemá se hrát – vyplněné jen v nabídce písní a jen tomu, kdo to smí vidět.</param>
public sealed record ScheduleSongDto(Guid Id, string Name, bool IsBanned = false);

public sealed record SchedulePersonDto(Guid Id, string FirstName, string LastName, string? Nickname, bool Declined, string? ShownAs)
{
    public string? ShownAs { get; } = Domain.People.Person.FirstNickname(ShownAs);
}

public sealed record ScheduleCellDto(Guid ColumnId, string? Text, IReadOnlyList<SchedulePersonDto> People)
{
    /// <summary>Buňka je ze zápisu písní (stejná data jako modul Písně).</summary>
    public bool FromSongs { get; init; }

    public IReadOnlyList<ScheduleSongDto> Songs { get; init; } = [];

    /// <summary>Kapela podle střídání – v buňce nic zapsaného není, je dopočítaná.</summary>
    public Guid? BandId { get; init; }
}

/// <summary>Neděle, na kterou podle střídání vychází kapela (a v rozpisu ji nepřebíjí ruční zápis).</summary>
public sealed record BandTurnDto(DateOnly Date, Guid ColumnId, Guid BandId, string BandName);

public sealed record ScheduleDayDto(DateOnly Date, string? Title, string? Note, bool IsExtra, IReadOnlyList<ScheduleCellDto> Cells);

public sealed record UnavailabilityDto(Guid PersonId, DateOnly Date, string? Note);

/// <summary>Rozpis za období: sloupce, dny (všechny neděle + dny navíc) a kdo kdy nemůže.</summary>
public sealed record ScheduleDto(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<ScheduleColumnDto> Columns,
    IReadOnlyList<ScheduleDayDto> Days,
    IReadOnlyList<UnavailabilityDto> Unavailability,
    bool CanEdit,
    bool CanSetup,
    MyBandsDto MyBands,
    bool CanSwapBands,
    Guid? BandColumnId);

/// <summary>
/// Kdy sloužím s kapelou: ve sloupcích <paramref name="ColumnIds"/> je zapsaný někdo z <paramref name="LeaderIds"/>
/// (vedoucí kapely, ve které hraju), nebo tam podle střídání vychází moje kapela (<paramref name="BandIds"/>).
/// </summary>
public sealed record MyBandsDto(IReadOnlyList<Guid> ColumnIds, IReadOnlyList<Guid> LeaderIds, IReadOnlyList<Guid> BandIds);

/// <summary>Člověk do výběru v buňce – štítky určují, ve kterém sloupci se nabídne.</summary>
public sealed record ScheduleCandidateDto(Guid Id, string FirstName, string LastName, IReadOnlyList<Guid> ServiceTypeIds, bool HasAccess, string? Nickname);

/// <summary>Moje služba. <paramref name="Band"/> = sloužím s kapelou, v rozpisu je zapsaný její vedoucí.</summary>
public sealed record MyDutyDto(
    DateOnly Date,
    string? DayTitle,
    Guid ColumnId,
    string ColumnName,
    string Color,
    string? Text,
    bool Declined,
    bool CanWithdraw,
    IReadOnlyList<PersonRefDto> With,
    string? Band = null);

/// <summary>Volné místo, kam se může člověk sám zapsat (má k tomu službu).</summary>
public sealed record OpenSlotDto(DateOnly Date, Guid ColumnId, string ColumnName, string Color);

public sealed record MyScheduleDto(
    IReadOnlyList<MyDutyDto> Duties,
    IReadOnlyList<DateOnly> UnavailableDates,
    IReadOnlyList<DateOnly> UpcomingSundays,
    IReadOnlyList<OpenSlotDto> OpenSlots);

public sealed record UpdateCellRequest(DateOnly Date, Guid ColumnId, IReadOnlyList<Guid>? PersonIds, string? Text);

/// <summary>Písně do jedné buňky (první, druhá, po kázání) v pořadí, jak se budou zpívat.</summary>
public sealed record UpdateSongCellRequest(DateOnly Date, Guid ColumnId, IReadOnlyList<Guid> SongIds);

public sealed record UpdateDayRequest(DateOnly Date, string? Title, string? Note);

public sealed record AddDayRequest(DateOnly Date, string? Title);

public sealed record SelfCellRequest(DateOnly Date, Guid ColumnId);

public sealed record DeclineRequest(DateOnly Date, Guid ColumnId, bool Declined);

public sealed record SetUnavailableRequest(DateOnly Date, bool Unavailable, string? Note);

public sealed record UpsertColumnRequest(
    string Name,
    string? Hint,
    string Color,
    ScheduleColumnKind Kind,
    Guid? ServiceTypeId,
    bool AllowSelfSignup,
    bool IsActive = true,
    Guid? SecondServiceTypeId = null,
    bool AllowOthers = false);

public sealed record ReorderColumnsRequest(IReadOnlyList<Guid> ColumnIds);

public sealed record CalendarTokenDto(string Token);

internal sealed class UpdateCellRequestValidator : AbstractValidator<UpdateCellRequest>
{
    public UpdateCellRequestValidator()
    {
        RuleFor(x => x.ColumnId).NotEmpty();
        RuleFor(x => x.Text).MaximumLength(ScheduleEntry.TextMaxLength);
        RuleFor(x => x.PersonIds!.Count).LessThanOrEqualTo(ScheduleEntry.MaxPeople).When(x => x.PersonIds is not null);
    }
}

internal sealed class UpdateSongCellRequestValidator : AbstractValidator<UpdateSongCellRequest>
{
    public UpdateSongCellRequestValidator()
    {
        RuleFor(x => x.ColumnId).NotEmpty();
        RuleFor(x => x.SongIds).NotNull();
        RuleFor(x => x.SongIds.Count).LessThanOrEqualTo(30).When(x => x.SongIds is not null);
    }
}

internal sealed class UpdateDayRequestValidator : AbstractValidator<UpdateDayRequest>
{
    public UpdateDayRequestValidator()
    {
        RuleFor(x => x.Title).MaximumLength(ScheduleDay.TitleMaxLength);
        RuleFor(x => x.Note).MaximumLength(ScheduleDay.NoteMaxLength);
    }
}

internal sealed class UpsertColumnRequestValidator : AbstractValidator<UpsertColumnRequest>
{
    public UpsertColumnRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(ScheduleColumn.NameMaxLength);
        RuleFor(x => x.Hint).MaximumLength(ScheduleColumn.HintMaxLength);
        RuleFor(x => x.Color).Must(c => ScheduleColumn.Colors.Contains(c, StringComparer.Ordinal))
            .WithMessage(_ => L.T("Neznámá barva.", "Unknown colour."));
        RuleFor(x => x.Kind).IsInEnum();
    }
}

internal sealed class SetUnavailableRequestValidator : AbstractValidator<SetUnavailableRequest>
{
    public SetUnavailableRequestValidator() => RuleFor(x => x.Note).MaximumLength(Unavailability.NoteMaxLength);
}
