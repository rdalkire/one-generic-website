using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StarterApp.Controllers;
using StarterApp.Data;

namespace StarterApp.Tests;

public sealed class CookiePolicyTests
{
    [Theory]
    [InlineData("Development", CookieSecurePolicy.SameAsRequest)]
    [InlineData("Production", CookieSecurePolicy.Always)]
    public async Task BrowserAndAntiforgeryCookiesUseConfiguredPolicies(
        string environmentName, CookieSecurePolicy expectedSecurePolicy)
    {
        await using var appDatabase = new SqliteConnection("Data Source=:memory:");
        await using var identityDatabase = new SqliteConnection("Data Source=:memory:");
        await appDatabase.OpenAsync();
        await identityDatabase.OpenAsync();
        await using (var app = new SomeDbContext(
            new DbContextOptionsBuilder<SomeDbContext>().UseSqlite(appDatabase).Options))
            await app.Database.MigrateAsync();
        await using (var identity = new SomeIdDbContext(
            new DbContextOptionsBuilder<SomeIdDbContext>().UseSqlite(identityDatabase).Options))
            await identity.Database.MigrateAsync();

        await using var factory = new WebApplicationFactory<HomeController>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(environmentName);
                builder.UseSetting(
                    "ContentAuthorization:PrimaryOwnerId",
                    "owner-id");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<SomeDbContext>();
                    services.RemoveAll<DbContextOptions<SomeDbContext>>();
                    services.RemoveAll<IDbContextOptionsConfiguration<SomeDbContext>>();
                    services.RemoveAll<SomeIdDbContext>();
                    services.RemoveAll<DbContextOptions<SomeIdDbContext>>();
                    services.RemoveAll<IDbContextOptionsConfiguration<SomeIdDbContext>>();
                    services.AddDbContext<SomeDbContext>(
                        options => options.UseSqlite(appDatabase));
                    services.AddDbContext<SomeIdDbContext>(
                        options => options.UseSqlite(identityDatabase));
                });
            });

        using var scope = factory.Services.CreateScope();
        var cookieOptions = scope.ServiceProvider
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var antiforgeryOptions = scope.ServiceProvider
            .GetRequiredService<IOptions<AntiforgeryOptions>>().Value;

        Assert.True(cookieOptions.Cookie.HttpOnly);
        Assert.True(cookieOptions.Cookie.IsEssential);
        Assert.Equal(SameSiteMode.Lax, cookieOptions.Cookie.SameSite);
        Assert.Equal(expectedSecurePolicy, cookieOptions.Cookie.SecurePolicy);

        Assert.True(antiforgeryOptions.Cookie.HttpOnly);
        Assert.True(antiforgeryOptions.Cookie.IsEssential);
        Assert.Equal(SameSiteMode.Strict, antiforgeryOptions.Cookie.SameSite);
        Assert.Equal(expectedSecurePolicy, antiforgeryOptions.Cookie.SecurePolicy);
    }
}
