using Core.Blog;

namespace StarterApp.Tests;

public sealed class HomeTextCoreTests
{
    [Fact]
    public void SiteIconIsAValidHomeTextName()
    {
        Assert.True(Enum.IsDefined(HomeTextName.SiteIcon));
    }

    [Fact]
    public void CreateOrReplaceStoresValidSiteIcon()
    {
        var store = new InMemoryHomeTextStore();
        var useCase = new CreateOrReplaceHomeText(store);
        const string svg = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path d="M12 2v20"/></svg>""";

        var result = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.SiteIcon, $"  {svg}  "));

        Assert.True(result.Succeeded);
        Assert.Equal(svg, store.Read(HomeTextName.SiteIcon)!.Value);
    }

    [Fact]
    public void CreateOrReplaceAllowsWhitespaceToClearSiteIcon()
    {
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.SiteIcon, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"));
        var useCase = new CreateOrReplaceHomeText(store);

        var result = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.SiteIcon, "  "));

        Assert.True(result.Succeeded);
        Assert.Equal(string.Empty, store.Read(HomeTextName.SiteIcon)!.Value);
    }

    [Fact]
    public void EditAllowsWhitespaceToClearSiteIcon()
    {
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.SiteIcon, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"));
        var useCase = new EditHomeText(store);

        var result = useCase.Execute(
            new EditHomeTextRequest(7, HomeTextName.SiteIcon, "  "));

        Assert.True(result.Succeeded);
        Assert.Equal(string.Empty, store.Read(HomeTextName.SiteIcon)!.Value);
    }

    [Theory]
    [InlineData("<svg")]
    [InlineData("<div>not svg</div>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><foreignObject><div /></foreignObject></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\"/>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><image href=\"https://example.test/icon.png\"/></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><path style=\"fill:url(https://example.test/paint)\"/></svg>")]
    public void InvalidSiteIconFailsWithoutChangingStore(string svg)
    {
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.SiteIcon, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"));
        var useCase = new CreateOrReplaceHomeText(store);

        var result = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.SiteIcon, svg));

        Assert.Equal(HomeTextValidationError.InvalidSvg, result.Error);
        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\"/>",
            store.Read(HomeTextName.SiteIcon)!.Value);
    }

    [Fact]
    public void OversizedSiteIconFailsWithoutChangingStore()
    {
        var padding = new string(' ', (64 * 1024) + 1);
        var svg = $"<svg xmlns=\"http://www.w3.org/2000/svg\">{padding}</svg>";
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.SiteIcon, "<svg xmlns=\"http://www.w3.org/2000/svg\"/>"));
        var useCase = new CreateOrReplaceHomeText(store);

        var result = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.SiteIcon, svg));

        Assert.Equal(HomeTextValidationError.InvalidSvg, result.Error);
        Assert.Equal("<svg xmlns=\"http://www.w3.org/2000/svg\"/>",
            store.Read(HomeTextName.SiteIcon)!.Value);
    }

    [Fact]
    public void CreateOrReplaceKeepsExistingId()
    {
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.IndexBody, "before"));
        var useCase = new CreateOrReplaceHomeText(store);

        var result = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.IndexBody, "after"));

        Assert.True(result.Succeeded);
        Assert.Equal(7, Assert.IsType<HomeTextRecord>(result.Value).Id);
        Assert.Equal("after", store.Read(HomeTextName.IndexBody)!.Value);
    }

    [Fact]
    public void EmptyValueAndUnknownNameFailWithoutChangingStore()
    {
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.IndexBody, "before"));
        var useCase = new CreateOrReplaceHomeText(store);

        Assert.Equal(HomeTextValidationError.EmptyValue,
            useCase.Execute(new CreateOrReplaceHomeTextRequest(
                HomeTextName.IndexBody, "  ")).Error);
        Assert.Equal("before", store.Read(HomeTextName.IndexBody)!.Value);
    }

    [Fact]
    public void RenameToAnExistingNameReturnsConflict()
    {
        var store = new InMemoryHomeTextStore(
            new HomeTextRecord(7, HomeTextName.IndexBody, "body"),
            new HomeTextRecord(8, HomeTextName.PrivacyBody, "privacy"));
        var useCase = new EditHomeText(store);

        var result = useCase.Execute(new EditHomeTextRequest(
            7, HomeTextName.PrivacyBody, "changed"));

        Assert.Equal(HomeTextValidationError.NameConflict, result.Error);
        Assert.Equal("body", store.Read(HomeTextName.IndexBody)!.Value);
    }

    [Fact]
    public void MissingIdReturnsNotFound()
    {
        var useCase = new EditHomeText(new InMemoryHomeTextStore());

        var result = useCase.Execute(new EditHomeTextRequest(
            99, HomeTextName.IndexBody, "changed"));

        Assert.Equal(HomeTextValidationError.NotFound, result.Error);
    }

    private sealed class InMemoryHomeTextStore : IHomeTextStore
    {
        private readonly Dictionary<HomeTextName, HomeTextRecord> _records;

        public InMemoryHomeTextStore(params HomeTextRecord[] records)
        {
            _records = records.ToDictionary(record => record.Name);
        }

        public IReadOnlyList<HomeTextRecord> List() => _records.Values.ToList();

        public HomeTextRecord? Read(HomeTextName name) =>
            _records.TryGetValue(name, out var record) ? record : null;

        public HomeTextRecord? Read(int id) =>
            _records.Values.SingleOrDefault(record => record.Id == id);

        public HomeTextRecord Create(HomeTextName name, string value)
        {
            var id = _records.Count == 0 ? 1 : _records.Values.Max(record => record.Id) + 1;
            var record = new HomeTextRecord(id, name, value);
            _records[name] = record;
            return record;
        }

        public HomeTextRecord Replace(HomeTextRecord record)
        {
            _records[record.Name] = record;
            return record;
        }

        public bool Delete(int id)
        {
            var record = _records.Values.SingleOrDefault(item => item.Id == id);
            if (record is null)
                return false;
            return _records.Remove(record.Name);
        }
    }
}
