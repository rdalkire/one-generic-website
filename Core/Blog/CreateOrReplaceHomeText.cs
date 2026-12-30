namespace Core.Blog;

public sealed record CreateOrReplaceHomeTextRequest(
    HomeTextName Name,
    string Value);

public sealed class CreateOrReplaceHomeText(IHomeTextStore store)
{
    public HomeTextResult Execute(CreateOrReplaceHomeTextRequest request)
    {
        if (!Enum.IsDefined(request.Name))
            return HomeTextResult.Failure(HomeTextValidationError.InvalidName);
        if (string.IsNullOrWhiteSpace(request.Value))
            return HomeTextResult.Failure(HomeTextValidationError.EmptyValue);

        var existing = store.Read(request.Name);
        if (existing is null)
            return HomeTextResult.Success(store.Create(request.Name, request.Value));

        return HomeTextResult.Success(store.Replace(
            existing with { Value = request.Value }));
    }
}
