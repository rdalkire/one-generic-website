using System.ComponentModel.DataAnnotations;
using Core.Blog;
using LibForBlog.BlogModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StarterApp.Data;
using StarterApp.Infrastructure;

namespace StarterApp.Tests;

public sealed class BaselineCharacterizationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly ServiceProvider _services;

    public BaselineCharacterizationTests()
    {
        _connection.Open();
        _services = new ServiceCollection()
            .AddDbContext<SomeDbContext>(options => options.UseSqlite(_connection))
            .BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SomeDbContext>().Database.EnsureCreated();
    }

    [Fact]
    public async Task SiteIconPersistsThroughEfHomeTextStoreAndKeepsExistingEnumValues()
    {
        Assert.Equal(0, (int)HomeTextNames.SiteName);
        Assert.Equal(1, (int)HomeTextNames.IndexBody);
        Assert.Equal(2, (int)HomeTextNames.PrivacyBody);
        Assert.Equal(3, (int)HomeTextNames.SiteIcon);

        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
        var store = new EfHomeTextStore(db);
        var useCase = new CreateOrReplaceHomeText(store);
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><path d=\"M0 0h10v10z\"/></svg>";

        var created = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.SiteIcon, svg));

        Assert.True(created.Succeeded);
        Assert.Equal(svg, store.Read(HomeTextName.SiteIcon)!.Value);
        Assert.Equal((int)HomeTextNames.SiteIcon,
            await db.HomeText
                .Where(item => item.Name == HomeTextNames.SiteIcon)
                .Select(item => (int)item.Name)
                .SingleAsync());
    }

    [Fact]
    public async Task WhitespaceSiteIconPersistsAsClearedEmptyValue()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
        var store = new EfHomeTextStore(db);
        var useCase = new CreateOrReplaceHomeText(store);

        var cleared = useCase.Execute(
            new CreateOrReplaceHomeTextRequest(HomeTextName.SiteIcon, "  "));

        Assert.True(cleared.Succeeded);
        Assert.Equal(string.Empty, store.Read(HomeTextName.SiteIcon)!.Value);
        Assert.Equal(string.Empty,
            (await db.HomeText.SingleAsync(item =>
                item.Name == HomeTextNames.SiteIcon)).Value);
    }

    [Fact]
    public async Task CreatingDuplicateNameReplacesValueWithoutCreatingAnotherRecord()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
        var original = new HomeText { Name = HomeTextNames.IndexBody, Value = "before" };
        db.HomeText.Add(original);
        await db.SaveChangesAsync();

        var useCase = new CreateOrReplaceHomeText(new EfHomeTextStore(db));
        var result = useCase.Execute(new CreateOrReplaceHomeTextRequest(
            HomeTextName.IndexBody, "after"));
        Assert.True(result.Succeeded);
        var saved = Assert.Single(await db.HomeText.AsNoTracking().ToListAsync());
        Assert.Equal(original.Id, saved.Id);
        Assert.Equal("after", saved.Value);
    }

    [Fact]
    public void SeedingDoesNotRecreateAnIndividualMissingHomeText()
    {
        SeedData.Initialize(_services);
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            db.HomeText.Remove(db.HomeText.Single(item => item.Name == HomeTextNames.IndexBody));
            db.SaveChanges();
        }

        SeedData.Initialize(_services);

        using var verification = _services.CreateScope();
        var values = verification.ServiceProvider.GetRequiredService<SomeDbContext>().HomeText.ToList();
        Assert.Equal(3, values.Count);
        Assert.DoesNotContain(values, item => item.Name == HomeTextNames.IndexBody);
    }

    [Fact]
    public void SeedingAddsMissingSiteIconToExistingDatabase()
    {
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            db.HomeText.AddRange(
                new HomeText { Name = HomeTextNames.SiteName, Value = "Existing site" },
                new HomeText { Name = HomeTextNames.IndexBody, Value = "Existing body" },
                new HomeText { Name = HomeTextNames.PrivacyBody, Value = "Existing privacy" });
            db.SaveChanges();
        }

        SeedData.Initialize(_services);

        using var verification = _services.CreateScope();
        var verificationDb = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
        var siteIcon = Assert.Single(verificationDb.HomeText,
            item => item.Name == HomeTextNames.SiteIcon);
        Assert.Equal(string.Empty, siteIcon.Value);
    }

    [Fact]
    public void SeedingDoesNotOverwriteExistingContentOrSeedMovies()
    {
        int originalId;
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            var item = new HomeText { Name = HomeTextNames.IndexBody, Value = "existing content" };
            db.HomeText.Add(item);
            db.SaveChanges();
            originalId = item.Id;
        }

        SeedData.Initialize(_services);
        SeedData.Initialize(_services);

        using var verification = _services.CreateScope();
        var dbAfterSeeding = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
        var saved = Assert.Single(dbAfterSeeding.HomeText,
            item => item.Name == HomeTextNames.IndexBody);
        Assert.Equal(originalId, saved.Id);
        Assert.Equal("existing content", saved.Value);
    }

    [Fact]
    public void SeedingFailsExplicitlyWhenDatabaseRejectsWrites()
    {
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "PRAGMA query_only = ON;";
            command.ExecuteNonQuery();
        }

        var error = Assert.Throws<SqliteException>(() => SeedData.Initialize(_services));
        Assert.Equal(8, error.SqliteErrorCode);

        using var verification = _services.CreateScope();
        var db = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
        Assert.Empty(db.HomeText);
    }

    [Fact]
    public void SeedingSucceedsOnReadOnlyConnectionWhenHomeTextIsPopulated()
    {
        SeedData.Initialize(_services);
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "PRAGMA query_only = ON;";
            command.ExecuteNonQuery();
        }

        SeedData.Initialize(_services);

        using var verification = _services.CreateScope();
        var db = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
        Assert.Equal(4, db.HomeText.Count());
    }

    [Fact]
    public void SeedingDoesNotWriteMoviesOnReadOnlyConnection()
    {
        using (var scope = _services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            db.HomeText.Add(new HomeText { Name = HomeTextNames.IndexBody, Value = "existing content" });
            db.HomeText.Add(new HomeText { Name = HomeTextNames.SiteIcon, Value = string.Empty });
            db.SaveChanges();
        }
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "PRAGMA query_only = ON;";
            command.ExecuteNonQuery();
        }

        SeedData.Initialize(_services);

        using var verification = _services.CreateScope();
        var dbAfterSeeding = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
        Assert.Equal("existing content", Assert.Single(dbAfterSeeding.HomeText,
            item => item.Name == HomeTextNames.IndexBody).Value);
    }

    [Fact]
    public async Task RemoveMoviesMigrationPreservesHomeTextAndRemovesExistingRows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SomeDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SomeDbContext(options);

        await db.Database.MigrateAsync("20220915200904_HomeTextUniqueness");
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO HomeText (Name, Value) VALUES (1, 'preserved');
                INSERT INTO Movie (Title, ReleaseDate, Genre, Price, Rating)
                VALUES ('retired', '2020-01-01', 'test', 1.0, 'PG');
                """;
            await command.ExecuteNonQueryAsync();
        }

        await db.Database.MigrateAsync();

        await using var verify = connection.CreateCommand();
        verify.CommandText = """
            SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Movie';
            """;
        Assert.Equal(0L, await verify.ExecuteScalarAsync());

        verify.CommandText = "SELECT COUNT(*) FROM HomeText WHERE Value='preserved';";
        Assert.Equal(1L, await verify.ExecuteScalarAsync());
    }

    [Fact]
    public async Task MigrationChainWillNotCreateOrRequireMovieTable()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SomeDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SomeDbContext(options);

        await db.Database.MigrateAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Movie';";
        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task ExistingMigrationsPreserveNullableStorageAndUniqueNames()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SomeDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SomeDbContext(options);
        await db.Database.MigrateAsync();

        db.HomeText.Add(new HomeText { Name = HomeTextNames.SiteName, Value = null });
        await db.SaveChangesAsync();
        db.HomeText.Add(new HomeText { Name = HomeTextNames.SiteName, Value = "duplicate" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task IdentityMigrationsCreateUsableUserStore()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SomeIdDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new SomeIdDbContext(options);

        await db.Database.MigrateAsync();

        Assert.Empty(await db.Users.ToListAsync());
    }

    [Fact]
    public void MissingHomeTextValueFailsInputValidation()
    {
        var item = new HomeText { Name = HomeTextNames.IndexBody, Value = null };
        var errors = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(item, new ValidationContext(item), errors, true);

        Assert.False(valid);
        Assert.Contains(errors, error => error.MemberNames.Contains(nameof(HomeText.Value)));
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }
}
