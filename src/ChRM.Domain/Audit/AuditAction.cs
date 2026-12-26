namespace ChRM.Domain.Audit;

public enum AuditAction
{
    AccessGranted = 1,
    AccessRevoked = 2,
    RoleAdded = 3,
    RoleRemoved = 4,
    PersonArchived = 5,
    PersonRestored = 6,
    ServiceAssigned = 7,
    ServiceRemoved = 8,
    ServiceTypeCreated = 9,
    ServiceTypeChanged = 10,
    PeopleImported = 11,
    InvitationSent = 12,
    BootstrapAdminCreated = 13,
    ChurchCreated = 14,
    ChurchRenamed = 15,
    InviteLinkRegenerated = 16,
    JoinRequestApproved = 17,
    JoinRequestRejected = 18,
    AccountLinked = 19,
    ScheduleImported = 20,
    ScheduleColumnsChanged = 21,
    ModulesChanged = 22,
    SongsImported = 23,
    RolePermissionsChanged = 24,
}
