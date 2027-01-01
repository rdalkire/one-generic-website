using Core.Identity;

namespace StarterApp.Tests;

public sealed class ApplicationPrincipalTests
{
    [Fact]
    public void AnonymousAndMachinePrincipalsDoNotReceiveHumanRoles()
    {
        var resolver = CreateResolver();

        Assert.Equal(ApplicationRole.Anonymous,
            resolver.Resolve(false, null, false).Role);
        Assert.Equal(ApplicationRole.Anonymous,
            resolver.Resolve(true, "unconfigured", false).Role);
        Assert.Equal(ApplicationRole.ContentMachine,
            resolver.Resolve(true, "automation", true).Role);
    }

    [Fact]
    public void PrimaryOwnerAndConfiguredEditorAreDistinct()
    {
        var resolver = CreateResolver();

        Assert.Equal(ApplicationRole.PrimaryOwner,
            resolver.Resolve(true, "owner", false).Role);
        Assert.Equal(ApplicationRole.ContentEditor,
            resolver.Resolve(true, "editor-a", false).Role);
    }

    [Fact]
    public void MissingAccountIdFailsClosed()
    {
        var resolver = CreateResolver();

        Assert.Equal(ApplicationRole.Anonymous,
            resolver.Resolve(true, null, false).Role);
        Assert.Equal(ApplicationRole.Anonymous,
            resolver.Resolve(true, " ", false).Role);
    }

    private static ApplicationPrincipalResolver CreateResolver() =>
        new("owner", new HashSet<string>(StringComparer.Ordinal) { "editor-a" });
}
