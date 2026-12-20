using ChRM.Domain.Common;

namespace ChRM.Domain.Bands;

/// <summary>Kapela (chválící tým). Členové mají nástroj a někteří jsou vedoucí kapely.</summary>
public sealed class Band : OrganizationScopedEntity
{
    public const int NameMaxLength = 100;
    public const int NoteMaxLength = 2000;

    private readonly List<BandMember> _members = [];

    private Band()
    {
    }

    public string Name { get; private set; } = null!;

    public string? Note { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<BandMember> Members => _members;

    public static Band Create(string name, string? note, DateTimeOffset now)
    {
        var band = new Band { CreatedAt = now };
        band.Update(name, note);
        return band;
    }

    public void Update(string name, string? note)
    {
        Name = Guard.Required(name, NameMaxLength, L.T("Název kapely", "Band name"));
        Note = Guard.Optional(note, NoteMaxLength, L.T("Poznámka", "Note"));
    }

    /// <summary>Přidá člena, nebo upraví existujícího (nástroj, vedoucí).</summary>
    public void SetMember(Guid personId, string? instrument, bool isLeader)
    {
        var member = _members.FirstOrDefault(m => m.PersonId == personId);
        if (member is null)
        {
            _members.Add(BandMember.Create(Id, personId, instrument, isLeader));
            return;
        }

        member.Update(instrument, isLeader);
    }

    public void RemoveMember(Guid personId) => _members.RemoveAll(m => m.PersonId == personId);
}

public sealed class BandMember : OrganizationScopedEntity
{
    public const int InstrumentMaxLength = 100;

    private BandMember()
    {
    }

    public Guid BandId { get; private set; }

    public Guid PersonId { get; private set; }

    /// <summary>Nástroj / role v kapele („kytara“, „zpěv“).</summary>
    public string? Instrument { get; private set; }

    public bool IsLeader { get; private set; }

    internal static BandMember Create(Guid bandId, Guid personId, string? instrument, bool isLeader)
    {
        var member = new BandMember { BandId = bandId, PersonId = personId };
        member.Update(instrument, isLeader);
        return member;
    }

    internal void Update(string? instrument, bool isLeader)
    {
        Instrument = Guard.Optional(instrument, InstrumentMaxLength, L.T("Nástroj", "Instrument"));
        IsLeader = isLeader;
    }
}
