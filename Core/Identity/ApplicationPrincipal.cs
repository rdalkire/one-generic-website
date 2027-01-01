namespace Core.Identity;

public sealed record ApplicationPrincipal(
    bool IsAuthenticated,
    ApplicationRole Role,
    string? StableAccountId);
