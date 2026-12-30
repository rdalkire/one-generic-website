using Core.Blog;

namespace StarterApp.Tests;

public sealed class HomeTextCoreTests
{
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
