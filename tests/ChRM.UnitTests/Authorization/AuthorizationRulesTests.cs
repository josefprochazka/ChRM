using ChRM.Application.Authorization;
using ChRM.Application.Groups;
using ChRM.Domain.Access;

namespace ChRM.UnitTests.Authorization;

public sealed class RolePermissionsTests
{
    [Fact]
    public void Member_gets_only_the_directory_the_rota_and_songs_to_read()
    {
        var permissions = RolePermissions.ForRole(Roles.Member);

        Assert.Equal([Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead], permissions.Order());
    }

    [Fact]
    public void Leader_can_lead_own_group_but_not_manage_people_or_access()
    {
        var permissions = RolePermissions.ForRole(Roles.Leader);

        Assert.Contains(Permissions.GroupsLead, permissions);
        Assert.Contains(Permissions.NotesReadAll, permissions);
        Assert.DoesNotContain(Permissions.GroupsManage, permissions);
        Assert.DoesNotContain(Permissions.PeopleManage, permissions);
        Assert.DoesNotContain(Permissions.AccessManage, permissions);
    }

    [Fact]
    public void Elder_sees_elders_notes_but_cannot_manage_access()
    {
        var permissions = RolePermissions.ForRole(Roles.Elder);

        Assert.Contains(Permissions.EldersNotes, permissions);
        Assert.DoesNotContain(Permissions.AccessManage, permissions);
        Assert.DoesNotContain(Permissions.EldersNotes, RolePermissions.ForRole(Roles.Leader));
        Assert.DoesNotContain(Permissions.EldersNotes, RolePermissions.ForRole(Roles.Member));
    }

    [Fact]
    public void Someone_with_a_service_sees_only_the_rota()
    {
        Assert.Equal([Permissions.ScheduleRead], RolePermissions.ForRole(Roles.Serving));
    }

    [Fact]
    public void Nobody_without_role_or_service_sees_anything()
    {
        Assert.Empty(RolePermissions.Effective([], ChRM.Domain.Organizations.ChurchModules.All));
    }

    [Fact]
    public void Admin_has_every_permission()
    {
        Assert.Equal(Permissions.All.Order(), RolePermissions.ForRole(Roles.Admin).Order());
    }

    [Fact]
    public void Church_can_change_what_a_role_may_do_but_never_the_admin()
    {
        var church = ChRM.Domain.Organizations.Organization.Create("Test", null, null, DateTimeOffset.UtcNow);
        church.SetRolePermissions(Roles.Member, PermissionRules.Complete([Permissions.SongsEdit]));

        var member = RolePermissions.Effective([Roles.Member], church.Modules, church.CustomRolePermissions);
        Assert.Equal([Permissions.SongsEdit, Permissions.SongsRead], member.Order());
        Assert.Contains(Permissions.ScheduleRead, RolePermissions.Effective([Roles.Musician], church.Modules, church.CustomRolePermissions));
        Assert.Throws<ChRM.Domain.Common.DomainException>(() => church.SetRolePermissions(Roles.Admin, []));

        church.SetRolePermissions(Roles.Member, null);
        Assert.Null(church.CustomRolePermissions);
    }

    [Fact]
    public void Stored_admin_only_permission_is_ignored()
    {
        var custom = new Dictionary<string, List<string>> { [Roles.Leader] = [Permissions.AccessManage, Permissions.SongsRead] };

        Assert.Equal([Permissions.SongsRead], RolePermissions.ForRole(Roles.Leader, custom));
    }

    [Theory]
    [InlineData("Kuchar")]
    [InlineData("admin")] // role jsou case-sensitive, nic se nedomýšlí
    [InlineData("")]
    public void Unknown_role_gets_nothing(string role)
    {
        Assert.Empty(RolePermissions.ForRole(role));
    }
}

public sealed class GroupAccessTests
{
    private static readonly Guid LeaderId = Guid.CreateVersion7();
    private static readonly GroupAccessInfo Group = new(Guid.CreateVersion7(), LeaderId, IsArchived: false);

    [Fact]
    public void Leader_of_this_group_can_lead_it() =>
        Assert.True(GroupAccess.CanLead(FakeCurrentUser.Leader(LeaderId), Group));

    [Fact]
    public void Leader_of_another_group_cannot_lead_it() =>
        Assert.False(GroupAccess.CanLead(FakeCurrentUser.Leader(), Group));

    [Fact]
    public void Admin_can_lead_any_group() =>
        Assert.True(GroupAccess.CanLead(FakeCurrentUser.Admin(), Group));

    [Fact]
    public void Member_set_as_leader_without_leader_role_cannot_lead()
    {
        // Role určuje UI a funkce – bez role Vedouci nepomůže ani to, že je člověk zapsaný jako vedoucí.
        Assert.False(GroupAccess.CanLead(FakeCurrentUser.Member(LeaderId), Group));
    }
}
