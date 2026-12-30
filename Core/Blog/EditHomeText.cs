namespace Core.Blog;

public sealed record EditHomeTextRequest(
    int Id,
    HomeTextName Name,
    string Value);

public sealed class EditHomeText(IHomeTextStore store)
{
    public HomeTextResult Execute(EditHomeTextRequest request)
    {
        if (!Enum.IsDefined(request.Name))
            return HomeTextResult.Failure(HomeTextValidationError.InvalidName);
        if (string.IsNullOrWhiteSpace(request.Value))
            return HomeTextResult.Failure(HomeTextValidationError.EmptyValue);

        var existing = store.Read(request.Id);
        if (existing is null)
            return HomeTextResult.Failure(HomeTextValidationError.NotFound);

        var conflicting = store.Read(request.Name);
        if (conflicting is not null && conflicting.Id != request.Id)
            return HomeTextResult.Failure(HomeTextValidationError.NameConflict);

        return HomeTextResult.Success(store.Replace(
            existing with { Name = request.Name, Value = request.Value }));
    }
}
