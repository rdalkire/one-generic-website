namespace Core.Blog;

public sealed record HomeTextResult
{
    public HomeTextRecord? Value { get; init; }
    public HomeTextValidationError? Error { get; init; }
    public bool Succeeded => Error is null;

    public static HomeTextResult Success(HomeTextRecord value) =>
        new() { Value = value };

    public static HomeTextResult Failure(HomeTextValidationError error) =>
        new() { Error = error };
}
