using ChRM.Domain.Common;

namespace ChRM.Domain.Audit;

/// <summary>
/// Auditní záznam změn oprávnění a přístupů. Jen přidávání, nikdy se nemění ani nemaže.
/// Ukládá jen Id osob, žádná jména ani e-maily (GDPR).
/// </summary>
public sealed class AuditLogEntry : OrganizationScopedEntity
{
    public const int DetailsMaxLength = 2000;

    private AuditLogEntry()
    {
    }

    public DateTimeOffset OccurredAt { get; private set; }

    public Guid? ActorPersonId { get; private set; }

    public AuditAction Action { get; private set; }

    public Guid? TargetPersonId { get; private set; }

    /// <summary>Krátký popis bez osobních údajů, např. název role nebo kód služby.</summary>
    public string? Details { get; private set; }

    public static AuditLogEntry Create(AuditAction action, Guid? actorPersonId, Guid? targetPersonId, string? details, DateTimeOffset now) =>
        new()
        {
            Action = action,
            ActorPersonId = actorPersonId,
            TargetPersonId = targetPersonId,
            Details = details is { Length: > DetailsMaxLength } ? details[..DetailsMaxLength] : details,
            OccurredAt = now,
        };
}
