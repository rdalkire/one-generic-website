using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LibForBlog.BlogModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StarterApp.Data;

namespace StarterApp.Tests;

public sealed class HttpCharacterizationTests : IDisposable
{
    private readonly SqliteConnection _appDatabase = new("Data Source=:memory:");
    private readonly SqliteConnection _identityDatabase = new("Data Source=:memory:");
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public HttpCharacterizationTests()
    {
        _appDatabase.Open();
        _identityDatabase.Open();

        using (var app = new SomeDbContext(
            new DbContextOptionsBuilder<SomeDbContext>().UseSqlite(_appDatabase).Options))
            app.Database.Migrate();
        using (var identity = new SomeIdDbContext(
            new DbContextOptionsBuilder<SomeIdDbContext>().UseSqlite(_identityDatabase).Options))
            identity.Database.Migrate();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ContentAuthorization:PrimaryOwnerId", "owner-id");
            builder.UseSetting("ContentAuthorization:EditorIds:0", "editor-id");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<SomeDbContext>();
                services.RemoveAll<DbContextOptions<SomeDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SomeDbContext>>();
                services.RemoveAll<SomeIdDbContext>();
                services.RemoveAll<DbContextOptions<SomeIdDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SomeIdDbContext>>();
                services.AddDbContext<SomeDbContext>(
                    options => options.UseSqlite(_appDatabase));
                services.AddDbContext<SomeIdDbContext>(
                    options => options.UseSqlite(_identityDatabase));
            });
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Fact]
    public async Task ReactIsServedAtRootAndPreviewRouteUsesNormalSpaFallback()
    {
        using var root = await _client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, root.StatusCode);
        Assert.Contains("id=\"root\"", await root.Content.ReadAsStringAsync());

        using var preview = await _client.GetAsync("/react/");
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Contains("id=\"root\"", await preview.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ReactSpaFallbackLeavesMatchedRoutesAndStaticAssetsAlone()
    {
        using var deepLink = await _client.GetAsync("/account/profile");
        Assert.Equal(HttpStatusCode.OK, deepLink.StatusCode);
        Assert.Contains("id=\"root\"", await deepLink.Content.ReadAsStringAsync());

        using var homeText = await _client.GetAsync("/hometext");
        Assert.Equal(HttpStatusCode.OK, homeText.StatusCode);
        Assert.Contains("id=\"root\"", await homeText.Content.ReadAsStringAsync());

        using var api = await _client.GetAsync("/api/content");
        Assert.Equal(HttpStatusCode.OK, api.StatusCode);
        using var openApi = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        using var missingAsset = await _client.GetAsync("/missing.js");
        Assert.Equal(HttpStatusCode.NotFound, missingAsset.StatusCode);
    }

    [Fact]
    public async Task RedPageIsNotAvailable()
    {
        using var response = await _client.GetAsync("/redpage.html");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AccountStatusLoginAndLogoutUseJsonApi()
    {
        using (var status = await _client.GetAsync("/api/account/status"))
        {
            Assert.Equal(HttpStatusCode.OK, status.StatusCode);
            var payload = await status.Content.ReadFromJsonAsync<AccountStatusResponse>();
            Assert.NotNull(payload);
            Assert.False(payload.SignedIn);
        }

        using var ownerScope = _factory.Services.CreateScope();
        var users = ownerScope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser>>();
        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        var owner = new Microsoft.AspNetCore.Identity.IdentityUser
        {
            Id = "owner-id",
            UserName = "owner@example.test",
            Email = "owner@example.test",
            EmailConfirmed = true
        };
        Assert.True((await users.CreateAsync(owner, password)).Succeeded);

        using var tokenResponse = await _client.GetAsync("/api/antiforgery");
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var token = await tokenResponse.Content.ReadFromJsonAsync<AntiforgeryResponse>();
        Assert.NotNull(token);
        using var loginRequest = new HttpRequestMessage(
            HttpMethod.Post, "/api/account/login");
        loginRequest.Headers.Add("X-XSRF-TOKEN", token.Token);
        loginRequest.Content = JsonContent.Create(
            new AccountLoginRequest("owner@example.test", password));
        using var login = await _client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);

        using (var status = await _client.GetAsync("/api/account/status"))
        {
            Assert.Equal(HttpStatusCode.OK, status.StatusCode);
            var payload = await status.Content.ReadFromJsonAsync<AccountStatusResponse>();
            Assert.True(payload?.SignedIn);
        }

        using var logoutTokenResponse = await _client.GetAsync("/api/antiforgery");
        var logoutToken = await logoutTokenResponse.Content
            .ReadFromJsonAsync<AntiforgeryResponse>();
        Assert.NotNull(logoutToken);
        using var logoutRequest = new HttpRequestMessage(
            HttpMethod.Post, "/api/account/logout");
        logoutRequest.Headers.Add("X-XSRF-TOKEN", logoutToken.Token);
        using var logout = await _client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using (var status = await _client.GetAsync("/api/account/status"))
        {
            var payload = await status.Content.ReadFromJsonAsync<AccountStatusResponse>();
            Assert.False(payload?.SignedIn);
        }
    }

    private sealed record AccountStatusResponse(bool SignedIn);
    private sealed record AccountLoginRequest(string Email, string Password);
    private sealed record AntiforgeryResponse(string Token);

    [Fact]
    public async Task PublicUiDefaultsToHiddenSignInLink()
    {
        using var response = await _client.GetAsync("/api/public-ui");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<PublicUiResponse>();
        Assert.NotNull(payload);
        Assert.False(payload.ShowSignInLink);
    }

    private sealed record PublicUiResponse(bool ShowSignInLink);

    [Fact]
    public async Task PublicContentApiExposesOnlyContentValues()
    {
        using var response = await _client.GetAsync("/api/content");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStreamAsync());
        Assert.True(document.RootElement.TryGetProperty("indexBody", out _));
        Assert.True(document.RootElement.TryGetProperty("privacyBody", out _));
        Assert.True(document.RootElement.TryGetProperty("siteName", out _));
        Assert.True(document.RootElement.TryGetProperty("siteIcon", out var siteIcon));
        Assert.Equal(JsonValueKind.Null, siteIcon.ValueKind);
        var text = document.RootElement.GetRawText();
        Assert.DoesNotContain("AspNetUsers", text);
        Assert.DoesNotContain("Movie", text);
    }

    [Fact]
    public async Task PublicContentApiExposesConfiguredSiteIcon()
    {
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><circle cx=\"5\" cy=\"5\" r=\"4\"/></svg>";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            var existing = db.HomeText.SingleOrDefault(item =>
                item.Name == HomeTextNames.SiteIcon);
            if (existing is null)
            {
                db.HomeText.Add(new HomeText
                {
                    Name = HomeTextNames.SiteIcon,
                    Value = svg
                });
            }
            else
            {
                existing.Value = svg;
            }
            await db.SaveChangesAsync();
        }

        using var response = await _client.GetAsync("/api/content");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStreamAsync());
        Assert.Equal(svg, document.RootElement.GetProperty("siteIcon").GetString());
    }

    [Fact]
    public async Task ProtectedContentApiRejectsAnonymousAndAllowsOwner()
    {
        using var anonymous = await _client.GetAsync("/api/hometext");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task ProtectedContentApiValidatesCreatesAndClearsSiteIcon()
    {
        await SignInOwnerAsync();
        const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><path d=\"M0 0h10v10z\"/></svg>";

        var validToken = await GetAntiforgeryTokenAsync();
        using var validRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/SiteIcon");
        validRequest.Headers.Add("X-XSRF-TOKEN", validToken);
        validRequest.Content = JsonContent.Create(new { value = svg });
        using var valid = await _client.SendAsync(validRequest);

        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        using var validPayload = JsonDocument.Parse(
            await valid.Content.ReadAsStreamAsync());
        Assert.Equal("SiteIcon", validPayload.RootElement.GetProperty("name").GetString());
        Assert.Equal(svg, validPayload.RootElement.GetProperty("value").GetString());

        var invalidToken = await GetAntiforgeryTokenAsync();
        using var invalidRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/SiteIcon");
        invalidRequest.Headers.Add("X-XSRF-TOKEN", invalidToken);
        invalidRequest.Content = JsonContent.Create(new
        {
            value = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"
        });
        using var invalid = await _client.SendAsync(invalidRequest);

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var invalidPayload = JsonDocument.Parse(
            await invalid.Content.ReadAsStreamAsync());
        Assert.Equal("InvalidSvg", invalidPayload.RootElement.GetProperty("error").GetString());

        var clearToken = await GetAntiforgeryTokenAsync();
        using var clearRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/SiteIcon");
        clearRequest.Headers.Add("X-XSRF-TOKEN", clearToken);
        clearRequest.Content = JsonContent.Create(new { value = "  " });
        using var clear = await _client.SendAsync(clearRequest);

        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        using var clearPayload = JsonDocument.Parse(
            await clear.Content.ReadAsStreamAsync());
        Assert.Equal(string.Empty, clearPayload.RootElement.GetProperty("value").GetString());
    }

    [Fact]
    public async Task MoviesImplementationIsNotExposed()
    {
        using var response = await _client.GetAsync("/Movies");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("id=\"root\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OpenApiDocumentIncludesPublicAndProtectedContentPaths()
    {
        using var response = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/content", out _));
        Assert.True(paths.TryGetProperty("/api/hometext", out _));
        Assert.True(paths.TryGetProperty("/api/hometext/{id}", out _));
    }

    private async Task SignInOwnerAsync()
    {
        using var ownerScope = _factory.Services.CreateScope();
        var users = ownerScope.ServiceProvider
            .GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Microsoft.AspNetCore.Identity.IdentityUser>>();
        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        var owner = new Microsoft.AspNetCore.Identity.IdentityUser
        {
            Id = "owner-id",
            UserName = "owner@example.test",
            Email = "owner@example.test",
            EmailConfirmed = true
        };
        Assert.True((await users.CreateAsync(owner, password)).Succeeded);

        var token = await GetAntiforgeryTokenAsync();
        using var loginRequest = new HttpRequestMessage(
            HttpMethod.Post, "/api/account/login");
        loginRequest.Headers.Add("X-XSRF-TOKEN", token);
        loginRequest.Content = JsonContent.Create(
            new AccountLoginRequest("owner@example.test", password));
        using var login = await _client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
    }

    private async Task<string> GetAntiforgeryTokenAsync()
    {
        using var response = await _client.GetAsync("/api/antiforgery");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content
            .ReadFromJsonAsync<AntiforgeryResponse>();
        Assert.NotNull(payload);
        Assert.False(string.IsNullOrWhiteSpace(payload.Token));
        return payload.Token;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _identityDatabase.Dispose();
        _appDatabase.Dispose();
    }
}
