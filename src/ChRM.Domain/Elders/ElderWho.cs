using System.Text.Json.Serialization;
using ChRM.Domain.Common;

namespace ChRM.Domain.Elders;

/// <summary>
/// Kdo – v agendě, u lidí i u úkolů staršovstva: všichni, vybraní lidé, nebo jen napsané jméno.
/// Ukládá se jako JSON přímo u záznamu. Záměrně to není vazba na osobu: z jejích údajů nejde zjistit, že je tu zmíněná.
/// </summary>
public sealed record ElderWho(bool Everyone, IReadOnlyList<Guid> PersonIds, string? Text)
{
    public const int MaxPeople = 30;
    public const int TextMaxLength = 200;

    public static ElderWho Nobody { get; } = new(false, [], null);

    public static ElderWho All { get; } = new(true, [], null);

    [JsonIgnore]
    public bool IsEmpty => !Everyone && PersonIds.Count == 0 && Text is null;

    public bool Equals(ElderWho? other) =>
        other is not null && Everyone == other.Everyone && Text == other.Text && PersonIds.SequenceEqual(other.PersonIds);

    public override int GetHashCode() => HashCode.Combine(Everyone, Text, PersonIds.Count);

    /// <summary>Uklidí vstup: bez duplicit; kdo řekne „všichni“, nemusí nikoho vyjmenovávat.</summary>
    internal static ElderWho Clean(ElderWho? who)
    {
        if (who is null)
        {
            return Nobody;
        }

        List<Guid> ids = who.Everyone ? [] : [.. (who.PersonIds ?? []).Distinct()];
        return ids.Count > MaxPeople
            ? throw new DomainException(L.T($"Najednou jde vybrat nejvýš {MaxPeople} lidí.", $"At most {MaxPeople} people can be selected."))
            : new ElderWho(who.Everyone, ids, Guard.Optional(who.Text, TextMaxLength, L.T("Jméno", "Name")));
    }
}