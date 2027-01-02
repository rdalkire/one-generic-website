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

        var isSiteIcon = request.Name == HomeTextName.SiteIcon;
        var value = request.Value.Trim();
        if (string.IsNullOrWhiteSpace(value) && isSiteIcon)
            value = string.Empty;
        else if (string.IsNullOrWhiteSpace(value))
            return HomeTextResult.Failure(HomeTextValidationError.EmptyValue);
        else if (isSiteIcon && !SvgValidator.IsValid(value))
            return HomeTextResult.Failure(HomeTextValidationError.InvalidSvg);
        else if (isSiteIcon)
            value = value.Trim();

        var existing = store.Read(request.Name);
        if (existing is null)
            return HomeTextResult.Success(store.Create(request.Name, value));

        return HomeTextResult.Success(store.Replace(
            existing with { Value = value }));
    }
}
