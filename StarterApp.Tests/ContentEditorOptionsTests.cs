using StarterApp.Authorization;

namespace StarterApp.Tests;

public sealed class ContentEditorOptionsTests
{
    [Fact]
    public void MissingPrimaryOwnerFailsClosed()
    {
        var options = new ContentEditorOptions();

        Assert.Throws<InvalidOperationException>(() => options.Validate());
        Assert.False(options.IsEditor("owner"));
    }

    [Fact]
    public void MalformedEditorIdentifierFailsClosed()
    {
        var options = new ContentEditorOptions
        {
            PrimaryOwnerId = "owner",
            EditorIds = [" editor "]
        };

        Assert.Throws<InvalidOperationException>(() => options.Validate());
    }

    [Fact]
    public void PrimaryOwnerAndListedEditorsAreAllowed()
    {
        var options = new ContentEditorOptions
        {
            PrimaryOwnerId = "owner",
            EditorIds = ["editor-a", "editor-b"]
        };

        options.Validate();
        Assert.True(options.IsPrimaryOwner("owner"));
        Assert.True(options.IsEditor("owner"));
        Assert.True(options.IsEditor("editor-a"));
        Assert.True(options.IsEditor("editor-b"));
        Assert.False(options.IsEditor("unconfigured"));
        Assert.False(options.IsEditor(null));
    }

    [Fact]
    public void RestartUsesAReplacementAllowlist()
    {
        var beforeRestart = new ContentEditorOptions
        {
            PrimaryOwnerId = "owner",
            EditorIds = ["editor-a"]
        };
        beforeRestart.Validate();
        Assert.True(beforeRestart.IsEditor("editor-a"));

        var afterRestart = new ContentEditorOptions
        {
            PrimaryOwnerId = "owner",
            EditorIds = ["editor-b"]
        };
        afterRestart.Validate();
        Assert.False(afterRestart.IsEditor("editor-a"));
        Assert.True(afterRestart.IsEditor("editor-b"));
    }

    [Fact]
    public void IdentityAccountMismatchDoesNotMatchAnIdentifier()
    {
        var options = new ContentEditorOptions
        {
            PrimaryOwnerId = "owner",
            EditorIds = ["configured-editor"]
        };
        options.Validate();

        Assert.False(options.IsEditor("configured-editor-at-another-identity-store"));
    }
}
