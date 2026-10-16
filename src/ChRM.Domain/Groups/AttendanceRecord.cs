using ChRM.Domain.Common;

namespace ChRM.Domain.Groups;

/// <summary>Docházka: osoba × skupinka × týden → byl / nebyl. Týden = datum jeho pondělí.</summary>
public sealed class AttendanceRecord : OrganizationScopedEntity
{
    private AttendanceRecord()
    {
    }

    public Guid GroupId { get; private set; }

    public Guid PersonId { get; private set; }

    public DateOnly WeekStart { get; private set; }

    public bool Present { get; private set; }

    public Guid RecordedByPersonId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public static AttendanceRecord Create(Guid groupId, Guid personId, DateOnly week, bool present, Guid recordedBy, DateTimeOffset now) =>
        new()
        {
            GroupId = groupId,
            PersonId = personId,
            WeekStart = WeekStartOf(week),
            Present = present,
            RecordedByPersonId = recordedBy,
            RecordedAt = now,
        };

    /// <summary>Pondělí týdne, do kterého datum patří (ISO týden začíná pondělím).</summary>
    public static DateOnly WeekStartOf(DateOnly date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }

    public void Change(bool present, Guid recordedBy, DateTimeOffset now)
    {
        Present = present;
        RecordedByPersonId = recordedBy;
        RecordedAt = now;
    }
}
