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

        var isSiteIcon = request.Name == HomeTextName.SiteIcon;
        var value = request.Value.Trim();
        if (string.IsNullOrWhiteSpace(value) && isSiteIcon)
            value = string.Empty;
        else if (string.IsNullOrWhiteSpace(value))
            return HomeTextResult.Failure(HomeTextValidationError.EmptyValue);
        else if (isSiteIcon && !SvgValidator.IsValid(value))
            return HomeTextResult.Failure(HomeTextValidationError.InvalidSvg);

        var existing = store.Read(request.Id);
        if (existing is null)
            return HomeTextResult.Failure(HomeTextValidationError.NotFound);

        var conflicting = store.Read(request.Name);
        if (conflicting is not null && conflicting.Id != request.Id)
            return HomeTextResult.Failure(HomeTextValidationError.NameConflict);

        return HomeTextResult.Success(store.Replace(
            existing with { Name = request.Name, Value = value }));
    }
}
