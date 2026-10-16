namespace ChRM.Domain.Common;

/// <summary>
/// Základ všech entit – identita přes Guid v7 (řaditelný podle času, nedá se uhodnout).
/// </summary>
public abstract class Entity
{
    // Ukázka: Guid.CreateVersion7 (.NET 9+) – časově řaditelné Id, šetrné k indexům v SQL Serveru.
    public Guid Id { get; protected init; } = Guid.CreateVersion7();

    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && other.Id == Id;

    public override int GetHashCode() => Id.GetHashCode();
}
