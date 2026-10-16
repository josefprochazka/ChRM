namespace ChRM.Domain.Common;

/// <summary>
/// Data patřící jednomu společenství. Infrastruktura podle tohoto rozhraní aplikuje
/// globální filtr dotazů a při uložení hlídá, že se data organizací nepromíchají.
/// </summary>
public interface IOrganizationScoped
{
    Guid OrganizationId { get; }
}
