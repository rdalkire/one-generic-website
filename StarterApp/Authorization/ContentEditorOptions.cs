namespace StarterApp.Authorization;

public sealed class ContentEditorOptions
{
    public const string SectionName = "ContentAuthorization";
    public string? PrimaryOwnerId { get; init; }
    public string[] EditorIds { get; init; } = [];

    public bool IsEditor(string? accountId)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            return false;

        if (string.Equals(accountId, PrimaryOwnerId, StringComparison.Ordinal))
            return true;

        return EditorIds.Any(editorId =>
            !string.IsNullOrWhiteSpace(editorId) &&
            string.Equals(accountId, editorId, StringComparison.Ordinal));
    }

    public bool IsPrimaryOwner(string? accountId) =>
        !string.IsNullOrWhiteSpace(accountId) &&
        string.Equals(accountId, PrimaryOwnerId, StringComparison.Ordinal);

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(PrimaryOwnerId) ||
            !string.Equals(PrimaryOwnerId, PrimaryOwnerId.Trim(), StringComparison.Ordinal))
            throw new InvalidOperationException(
                "ContentAuthorization:PrimaryOwnerId is required.");

        if (EditorIds.Any(editorId =>
            string.IsNullOrWhiteSpace(editorId) ||
            !string.Equals(editorId, editorId.Trim(), StringComparison.Ordinal)))
            throw new InvalidOperationException(
                "ContentAuthorization:EditorIds contains an invalid account identifier.");

        if (EditorIds.Contains(PrimaryOwnerId, StringComparer.Ordinal))
            return;
    }
}
