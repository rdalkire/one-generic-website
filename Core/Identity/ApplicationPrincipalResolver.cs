using Core.Identity;

namespace Core.Identity;

public sealed class ApplicationPrincipalResolver(
    string primaryOwnerId,
    IReadOnlySet<string> configuredEditorIds) : IApplicationPrincipalResolver
{
    public ApplicationPrincipal Resolve(
        bool isAuthenticated,
        string? stableAccountId,
        bool isMachineCredential)
    {
        if (!isAuthenticated)
            return new ApplicationPrincipal(false, ApplicationRole.Anonymous, null);
        if (isMachineCredential)
            return new ApplicationPrincipal(true, ApplicationRole.ContentMachine, stableAccountId);
        if (string.IsNullOrWhiteSpace(stableAccountId))
            return new ApplicationPrincipal(true, ApplicationRole.Anonymous, null);
        if (string.Equals(stableAccountId, primaryOwnerId, StringComparison.Ordinal))
            return new ApplicationPrincipal(true, ApplicationRole.PrimaryOwner, stableAccountId);
        if (configuredEditorIds.Contains(stableAccountId))
            return new ApplicationPrincipal(true, ApplicationRole.ContentEditor, stableAccountId);
        return new ApplicationPrincipal(true, ApplicationRole.Anonymous, stableAccountId);
    }
}
