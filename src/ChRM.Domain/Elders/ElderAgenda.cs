using ChRM.Domain.Common;

namespace ChRM.Domain.Elders;

/// <summary>Setkání staršovstva: kdy je a kdy začíná. Body jsou <see cref="ElderAgendaItem"/>.</summary>
public sealed class ElderMeeting : OrganizationScopedEntity
{
    public const int DefaultStart = 20 * 60;

    private ElderMeeting()
    {
    }

    public DateOnly Date { get; private set; }

    /// <summary>Začátek v minutách od půlnoci (20:00 = 1200).</summary>
    public int StartMinutes { get; private set; }

    public static ElderMeeting Create(DateOnly date, int startMinutes)
    {
        var meeting = new ElderMeeting();
        meeting.Set(date, startMinutes);
        return meeting;
    }

    public void Set(DateOnly date, int startMinutes)
    {
        if (startMinutes is < 0 or >= 24 * 60)
        {
            throw new DomainException(L.T("Začátek není platný čas.", "The start is not a valid time."));
        }

        Date = date;
        StartMinutes = startMinutes;
    }
}

/// <summary>Bod agendy. Bez setkání = téma v zásobníku na některé příště.</summary>
public sealed class ElderAgendaItem : OrganizationScopedEntity
{
    public const int TopicMaxLength = 500;
    public const int TextMaxLength = 10_000;
    public const int MaxMinutes = 600;

    private ElderAgendaItem()
    {
    }

    public Guid? MeetingId { get; private set; }

    public int SortOrder { get; private set; }

    /// <summary>Smí být prázdné – řádek se nejdřív přidá a teprve pak vyplňuje.</summary>
    public string? Topic { get; private set; }

    public ElderWho Who { get; private set; } = ElderWho.Nobody;

    public string? Comment { get; private set; }

    public int? Minutes { get; private set; }

    public bool Done { get; private set; }

    public string? Decision { get; private set; }

    /// <summary>Čím se řádek pozná při opakovaném importu ze sheetu, i když ho mezitím někdo upravil.</summary>
    public string? ImportKey { get; private set; }

    public static ElderAgendaItem Create(Guid? meetingId, int sortOrder, string? topic, ElderWho? who = null, int? minutes = null, string? importKey = null)
    {
        var item = new ElderAgendaItem { MeetingId = meetingId, SortOrder = sortOrder, ImportKey = importKey };
        item.SetTopic(topic);
        item.SetWho(who);
        item.SetMinutes(minutes);
        return item;
    }

    public void SetTopic(string? topic) => Topic = Guard.Optional(topic, TopicMaxLength, L.T("Téma", "Topic"));

    public void SetWho(ElderWho? who) => Who = ElderWho.Clean(who);

    public void SetComment(string? comment) => Comment = Guard.Optional(comment, TextMaxLength, L.T("Komentář", "Comment"));

    public void SetDecision(string? decision) => Decision = Guard.Optional(decision, TextMaxLength, L.T("Rozhodnutí", "Decision"));

    public void SetDone(bool done) => Done = done;

    public void SetMinutes(int? minutes) => Minutes = minutes switch
    {
        null or 0 => null,
        > 0 and <= MaxMinutes => minutes,
        _ => throw new DomainException(L.T($"Délka je nejvýš {MaxMinutes} minut.", $"The length is at most {MaxMinutes} minutes.")),
    };

    public void MoveTo(Guid? meetingId, int sortOrder)
    {
        MeetingId = meetingId;
        SortOrder = sortOrder;
    }
}