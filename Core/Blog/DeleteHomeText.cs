namespace Core.Blog;

public sealed class DeleteHomeText(IHomeTextStore store)
{
    public HomeTextResult Execute(int id)
    {
        var existing = store.Read(id);
        if (existing is null)
            return HomeTextResult.Failure(HomeTextValidationError.NotFound);

        return store.Delete(id)
            ? HomeTextResult.Success(existing)
            : HomeTextResult.Failure(HomeTextValidationError.NotFound);
    }
}
