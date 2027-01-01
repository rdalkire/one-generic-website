namespace Core.Identity;

public interface IApplicationPrincipalResolver
{
    ApplicationPrincipal Resolve(
        bool isAuthenticated,
        string? stableAccountId,
        bool isMachineCredential);
}
