using ChRM.Application.Authorization;
using ChRM.Application.Groups;
using ChRM.Domain.Access;
using ChRM.Domain.Services;

namespace ChRM.UnitTests.Authorization;

public sealed class RolePermissionsTests
{
    [Fact]
    public void Member_gets_only_things_to_read()
    {
        var permissions = RolePermissions.ForRole(Roles.Member);

        Assert.Equal([Permissions.GroupsRead, Permissions.PeopleDirectory, Permissions.ScheduleRead, Permissions.SongsRead], permissions.Order());
    }

    [Fact]
    public void Roles_come_from_the_groups_a_person_belongs_to()
    {
        (string, ServiceKind) elder = (WellKnownServices.Elder, ServiceKind.Leadership);
        (string, ServiceKind) musician = (WellKnownServices.Musician, ServiceKind.Service);
        (string, ServiceKind) greeter = ("vitac", ServiceKind.Service);

        Assert.Equal([Roles.NonMember], Roles.Of([], []));
        Assert.Equal([Roles.Member], Roles.Of([Roles.Member], []));
        Assert.Equal([Roles.Serving], Roles.Of([], [greeter]));
        Assert.Equal([Roles.Elder], Roles.Of([], [elder]));
        Assert.Equal([Roles.Vicar], Roles.Of([], [(WellKnownServices.Vicar, ServiceKind.Leadership)]));
        Assert.Equal([Roles.Member, Roles.Musician, Roles.Serving, Roles.Elder, Roles.Admin], Roles.Of([Roles.Admin, Roles.Member], [elder, musician]));
    }

    [Theory]
    [InlineData(WellKnownServices.GroupLeader)]
    [InlineData(WellKnownServices.ServiceLeader)]
    public void Leader_label_is_a_tag_like_any_other_and_makes_a_servant(string code)
    {
        Assert.Equal(ServiceKind.Service, ChRM.Domain.Schedule.ChurchDefaults.ServiceTypes().Single(s => s.Code == code).Kind);
        Assert.Equal([Roles.Member, Roles.Serving], Roles.Of([Roles.Member], [(code, ServiceKind.Service)]));
        Assert.Contains(Permissions.ScheduleRead, RolePermissions.Effective(Roles.Of([], [(code, ServiceKind.Service)])));
    }

    [Fact]
    public void Band_leader_is_a_role_that_manages_bands_and_can_do_all_a_musician_can()
    {
        var permissions = RolePermissions.Effective(Roles.Of([], [(WellKnownServices.BandLeader, ServiceKind.Leadership)]));

        Assert.Contains(Permissions.BandsManage, permissions);
        Assert.Superset(RolePermissions.ForRole(Roles.Musician).ToHashSet(), permissions.ToHashSet());
        Assert.Equal(PermissionRules.Complete(permissions).Order(), permissions.Order());
    }

    [Fact]
    public void Group_that_gives_a_role_cannot_be_deactivated()
    {
        var elders = ServiceType.Create(WellKnownServices.Elder, "Starší", null, ServiceKind.Leadership, "violet");

        Assert.Throws<ChRM.Domain.Common.DomainException>(() => elders.SetActive(false));
    }

    [Fact]
    public void Elder_sees_elders_notes_but_cannot_manage_access()
    {
        var permissions = RolePermissions.ForRole(Roles.Elder);

        Assert.Contains(Permissions.EldersNotes, permissions);
        // Vikář je samostatná role, zatím se stejnými právy.
        Assert.Equal(permissions.Order(), RolePermissions.ForRole(Roles.Vicar).Order());
        Assert.DoesNotContain(Permissions.AccessManage, permissions);
        Assert.DoesNotContain(Permissions.EldersNotes, RolePermissions.ForRole(Roles.Musician));
        Assert.DoesNotContain(Permissions.EldersNotes, RolePermissions.ForRole(Roles.Member));
    }

    [Fact]
    public void Someone_with_a_service_sees_the_rota_and_roles_and_tags()
    {
        Assert.Equal(new[] { Permissions.ScheduleRead, Permissions.TeamsRead }.Order(), RolePermissions.ForRole(Roles.Serving).Order());
    }

    [Fact]
    public void Nobody_without_role_or_service_sees_anything()
    {
        Assert.Empty(RolePermissions.Effective([Roles.NonMember]));
    }

    [Fact]
    public void Roles_and_tags_are_visible_to_those_who_serve_elders_and_vicars()
    {
        Assert.Equal(
            new[] { Roles.Serving, Roles.Elder, Roles.Vicar }.Order(),
            Roles.Configurable.Where(role => RolePermissions.ForRole(role).Contains(Permissions.TeamsRead)).Order());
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

        var member = RolePermissions.Effective([Roles.Member], church.CustomRolePermissions);
        Assert.Equal([Permissions.SongsEdit, Permissions.SongsRead], member.Order());
        Assert.Contains(Permissions.ScheduleRead, RolePermissions.Effective([Roles.Musician], church.CustomRolePermissions));
        Assert.Throws<ChRM.Domain.Common.DomainException>(() => church.SetRolePermissions(Roles.Admin, []));

        church.SetRolePermissions(Roles.Member, null);
        Assert.Null(church.CustomRolePermissions);
    }

    [Fact]
    public void Admin_can_grant_everything_except_managing_access()
    {
        Assert.Equal([Permissions.AccessManage], Permissions.All.Where(p => !PermissionRules.CanGrant(p)));
    }

    [Fact]
    public void Elders_section_is_only_for_elders_and_vicars_even_if_stored_for_someone_else()
    {
        Assert.Equal([Roles.Elder, Roles.Vicar], Roles.Configurable.Where(r => PermissionRules.CanGrantTo(r, Permissions.EldersNotes)));
        Assert.False(PermissionRules.CanGrantTo("vlastni-role", Permissions.EldersNotes));

        var custom = new Dictionary<string, List<string>> { [Roles.Member] = [Permissions.EldersNotes, Permissions.SongsRead], ["vlastni-role"] = [Permissions.EldersNotes] };
        Assert.Equal([Permissions.SongsRead], RolePermissions.Effective([Roles.Member, "vlastni-role"], custom));
    }

    [Fact]
    public void Stored_admin_only_permission_is_ignored()
    {
        var custom = new Dictionary<string, List<string>> { [Roles.Elder] = [Permissions.AccessManage, Permissions.SongsRead] };

        Assert.Equal([Permissions.SongsRead], RolePermissions.ForRole(Roles.Elder, custom));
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
    public void Members_are_edited_by_any_group_leader_and_admin_only()
    {
        Assert.True(GroupAccess.CanEditMembers(FakeCurrentUser.Member(), [Guid.CreateVersion7()]));
        Assert.True(GroupAccess.CanEditMembers(FakeCurrentUser.Admin(), []));
        Assert.False(GroupAccess.CanEditMembers(FakeCurrentUser.Leader(), []));
    }

    [Fact]
    public void Admin_can_lead_any_group() =>
        Assert.True(GroupAccess.CanLead(FakeCurrentUser.Admin(), Group));

    [Fact]
    public void Being_set_as_leader_is_not_enough_for_attendance_without_the_permission()
    {
        // Členy vedoucí měnit smí, docházku zapisovat smí, až když to správce povolí jeho roli.
        Assert.False(GroupAccess.CanLead(FakeCurrentUser.Member(LeaderId), Group));
    }
}
