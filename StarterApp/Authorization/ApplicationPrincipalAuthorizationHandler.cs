using Core.Identity;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace StarterApp.Authorization;

public sealed class ApplicationPrincipalAuthorizationHandler(
    IApplicationPrincipalResolver resolver)
    : AuthorizationHandler<ApplicationPrincipalRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ApplicationPrincipalRequirement requirement)
    {
        var principal = resolver.Resolve(
            context.User.Identity?.IsAuthenticated == true,
            context.User.FindFirstValue(ClaimTypes.NameIdentifier),
            false);
        if (requirement.AcceptedRoles.Contains(principal.Role))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
