using Core.Identity;
using Microsoft.AspNetCore.Authorization;

namespace StarterApp.Authorization;

public sealed class ApplicationPrincipalRequirement(
    params ApplicationRole[] acceptedRoles) : IAuthorizationRequirement
{
    public IReadOnlySet<ApplicationRole> AcceptedRoles { get; } =
        new HashSet<ApplicationRole>(acceptedRoles);
}
