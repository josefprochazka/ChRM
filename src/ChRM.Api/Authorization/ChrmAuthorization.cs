using ChRM.Application.Authorization;
using ChRM.Application.Profile;
using ChRM.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace ChRM.Api.Authorization;

/// <summary>Endpoint vyžaduje oprávnění (ne roli) – mapování role → oprávnění je v <see cref="RolePermissions"/>.</summary>
public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(ChrmPolicyProvider.PermissionPrefix + permission);

/// <summary>Endpoint vyžaduje přidělenou službu (štítek), např. sekce jen pro hudebníky. Admin projde vždy.</summary>
public sealed class RequireServiceAttribute(string serviceCode) : AuthorizeAttribute(ChrmPolicyProvider.ServicePrefix + serviceCode);

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed record ServiceRequirement(string ServiceCode) : IAuthorizationRequirement;

// Ukázka: vlastní IAuthorizationPolicyProvider – policy „perm:xyz“ a „service:xyz“ vznikají dynamicky,
// není potřeba registrovat policy pro každé oprávnění nebo službu zvlášť.
internal sealed class ChrmPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public const string PermissionPrefix = "perm:";
    public const string ServicePrefix = "service:";

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(PermissionPrefix, StringComparison.Ordinal))
        {
            return Build(new PermissionRequirement(policyName[PermissionPrefix.Length..]));
        }

        if (policyName.StartsWith(ServicePrefix, StringComparison.Ordinal))
        {
            return Build(new ServiceRequirement(policyName[ServicePrefix.Length..]));
        }

        return await base.GetPolicyAsync(policyName);
    }

    private static AuthorizationPolicy Build(IAuthorizationRequirement requirement) =>
        new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(ChrmClaimTypes.PersonId)
            .RequireClaim(ChrmClaimTypes.OrganizationId)
            .AddRequirements(requirement)
            .Build();
}

// Ukázka: authorization policy – handler rozhoduje podle rolí v cookie (role se načítají čerstvě při každém požadavku).
internal sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var roles = context.User.FindAll(ChrmClaimTypes.ChurchRole).Select(c => c.Value);
        var modules = context.User.FindAll(ChrmClaimTypes.ChurchModule).Select(c => c.Value);
        if (RolePermissions.HasEffectivePermission(roles, modules, requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

internal sealed class ServiceHandler(IMeService me) : AuthorizationHandler<ServiceRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ServiceRequirement requirement)
    {
        if (await me.HasServiceAsync(requirement.ServiceCode, CancellationToken.None))
        {
            context.Succeed(requirement);
        }
    }
}
