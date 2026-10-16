namespace ChRM.Domain.Common;

/// <summary>Porušení business pravidla – API ho vrací jako 400 Bad Request.</summary>
public sealed class DomainException(string message) : Exception(message);
