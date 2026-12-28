using ChRM.Domain.Elders;

namespace ChRM.Application.Elders;

/// <summary>Člověk na výběr. Seznam je zvlášť jen pro staršovstvo, aby nezáležel na jiných právech.</summary>
/// <param name="IsElder">Starší nebo vikář.</param>
public sealed record ElderPersonDto(Guid Id, string FirstName, string LastName, string? Nickname, string? ShownAs, bool IsElder, bool IsArchived);

public sealed record ElderAgendaItemDto(
    Guid Id, Guid? MeetingId, int SortOrder, string? Topic, ElderWho Who, string? Comment, int? Minutes, bool Done, string? Decision);

public sealed record ElderMeetingDto(Guid Id, DateOnly Date, int StartMinutes, IReadOnlyList<ElderAgendaItemDto> Items);

/// <param name="Meetings">Od nejnovějšího.</param>
/// <param name="Backlog">Témata na některé příště.</param>
public sealed record ElderAgendaDto(IReadOnlyList<ElderMeetingDto> Meetings, bool HasMore, IReadOnlyList<ElderAgendaItemDto> Backlog);

public sealed record CreateElderMeetingRequest(DateOnly Date, int StartMinutes = ElderMeeting.DefaultStart);

public sealed record UpdateElderMeetingRequest(DateOnly Date, int StartMinutes);

public sealed record CreateElderItemRequest(Guid? MeetingId, string? Topic);

/// <summary>
/// Jen to, co se změnilo: null = beze změny, prázdný text / 0 minut / prázdné „kdo“ = smazat.
/// Když dva lidé upravují různá pole stejného řádku, nepřepíšou si je.
/// </summary>
public sealed record UpdateElderItemRequest(string? Topic, ElderWho? Who, string? Comment, int? Minutes, bool? Done, string? Decision);

/// <param name="MeetingId">null = zpátky mezi témata na příště.</param>
/// <param name="Position">Kolikátý bod to má být (od 0); null = na konec.</param>
public sealed record MoveElderItemRequest(Guid? MeetingId, int? Position);

public sealed record ElderCaseDto(
    Guid Id, ElderCaseKind Kind, ElderWho Subject, ElderWho Responsible, ElderWho Step1, ElderWho Step2, ElderWho Step3, string? Note);

public sealed record CreateElderCaseRequest(ElderCaseKind Kind, ElderWho Subject);

/// <summary>Jen to, co se změnilo (viz <see cref="UpdateElderItemRequest"/>).</summary>
public sealed record UpdateElderCaseRequest(
    ElderCaseKind? Kind, ElderWho? Subject, ElderWho? Responsible, ElderWho? Step1, ElderWho? Step2, ElderWho? Step3, string? Note);

public sealed record ElderTaskDto(Guid Id, DateOnly Date, ElderWho Who, string Text, string? Note, bool Done);

public sealed record CreateElderTaskRequest(DateOnly Date, ElderWho? Who, string Text);

/// <summary>Jen to, co se změnilo (viz <see cref="UpdateElderItemRequest"/>).</summary>
public sealed record UpdateElderTaskRequest(DateOnly? Date, ElderWho? Who, string? Text, string? Note, bool? Done);

/// <param name="UnknownNames">Jména, která nejde přiřadit člověku v appce (od nejčastějšího). Bez přiřazení zůstanou jako text.</param>
public sealed record ElderImportResultDto(
    bool Committed,
    int Meetings,
    int Items,
    int Topics,
    int Cases,
    int Tasks,
    int Skipped,
    IReadOnlyList<string> UnknownNames,
    IReadOnlyList<string> Warnings);

public interface IElderBoardRepository
{
    Task<IReadOnlyList<ElderMeeting>> ListMeetingsAsync(int? take, CancellationToken cancellationToken);

    Task<ElderMeeting?> GetMeetingAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> MeetingExistsAsync(DateOnly date, Guid? exceptId, CancellationToken cancellationToken);

    /// <summary>Body vybraných setkání, nebo (null) témata na příště.</summary>
    Task<IReadOnlyList<ElderAgendaItem>> ListItemsAsync(IReadOnlyList<Guid>? meetingIds, CancellationToken cancellationToken);

    Task<ElderAgendaItem?> GetItemAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ElderCase>> ListCasesAsync(CancellationToken cancellationToken);

    Task<ElderCase?> GetCaseAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ElderTask>> ListTasksAsync(bool onlyOpen, CancellationToken cancellationToken);

    Task<ElderTask?> GetTaskAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Klíče témat, která už jednou přišla ze sheetu (i když se mezitím přesunula do setkání).</summary>
    Task<IReadOnlyList<string>> ListItemImportKeysAsync(CancellationToken cancellationToken);

    void Add(object entity);

    void Remove(object entity);
}