namespace ChRM.Domain.People;

/// <summary>Štítek člen / nečlen. Enum místo boolu – časem může přibýt další stav.</summary>
public enum MembershipStatus
{
    NonMember = 0,
    Member = 1,
}
