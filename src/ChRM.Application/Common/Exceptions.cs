namespace ChRM.Application.Common;

/// <summary>Záznam neexistuje – nebo patří jiné organizaci (globální filtr ho skryje). API vrací 404.</summary>
public sealed class NotFoundException(string resource, object key)
    : Exception($"{resource} '{key}' nebyl nalezen.");

/// <summary>Uživatel je přihlášený, ale na akci nemá právo. API vrací 403.</summary>
public sealed class ForbiddenAccessException(string message = "Na tuto akci nemáte oprávnění.")
    : Exception(message);

/// <summary>Kolize se stávajícími daty (duplicita, souběžná změna). API vrací 409.</summary>
public sealed class ConflictException(string message) : Exception(message);
