using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Net.Http.Json;
using LibForBlog.BlogModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StarterApp.Controllers;
using StarterApp.Data;

namespace StarterApp.Tests;

public sealed class HttpCharacterizationTests : IDisposable
{
    private readonly SqliteConnection _appDatabase = new("Data Source=:memory:");
    private readonly SqliteConnection _identityDatabase = new("Data Source=:memory:");
    private readonly CapturingEmailSender _emailSender = new();
    private readonly WebApplicationFactory<HomeController> _factory;
    private readonly HttpClient _client;

    public HttpCharacterizationTests()
    {
        _appDatabase.Open();
        _identityDatabase.Open();

        using (var app = new SomeDbContext(
            new DbContextOptionsBuilder<SomeDbContext>().UseSqlite(_appDatabase).Options))
        {
            app.Database.Migrate();
        }

        using (var identity = new SomeIdDbContext(
            new DbContextOptionsBuilder<SomeIdDbContext>().UseSqlite(_identityDatabase).Options))
        {
            identity.Database.Migrate();
        }

        _factory = new WebApplicationFactory<HomeController>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ContentAuthorization:PrimaryOwnerId", "owner-id");
            builder.UseSetting("ContentAuthorization:EditorIds:0", "editor-id");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ContentAuthorization:PrimaryOwnerId"] = "owner-id",
                    ["ContentAuthorization:EditorIds:0"] = "editor-id"
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<SomeDbContext>();
                services.RemoveAll<DbContextOptions<SomeDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SomeDbContext>>();
                services.RemoveAll<SomeIdDbContext>();
                services.RemoveAll<DbContextOptions<SomeIdDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SomeIdDbContext>>();
                services.AddDbContext<SomeDbContext>(options => options.UseSqlite(_appDatabase));
                services.AddDbContext<SomeIdDbContext>(options => options.UseSqlite(_identityDatabase));
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(_emailSender);
            });
        });
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
    }

    [Theory]
    [InlineData("/", "(home index body)")]
    [InlineData("/Home/Privacy", "(privacy policy text)")]
    public async Task PublicPagesAreAvailable(string path, string expectedContent)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expectedContent, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PublicContentApiExposesOnlyContentValues()
    {
        using var response = await _client.GetAsync("/api/content");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStreamAsync());
        Assert.True(json.RootElement.TryGetProperty("indexBody", out _));
        Assert.True(json.RootElement.TryGetProperty("privacyBody", out _));
        Assert.True(json.RootElement.TryGetProperty("siteName", out _));
        var text = json.RootElement.GetRawText();
        Assert.DoesNotContain("AspNetUsers", text);
        Assert.DoesNotContain("Movie", text);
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
        Assert.True(paths.TryGetProperty("/api/hometext/{name}", out _));
    }

    [Fact]
    public async Task ProtectedContentApiRejectsAnonymousAndAllowsOwner()
    {
        using (var anonymous = await _client.GetAsync("/api/hometext"))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        await SignInAsync();
        using var owner = await _client.GetAsync("/api/hometext");
        Assert.Equal(HttpStatusCode.OK, owner.StatusCode);
    }

    [Fact]
    public async Task ContentApiCreateReplaceEditAndDeleteHaveStableErrors()
    {
        await SignInAsync();
        var page = await _client.GetStringAsync("/HomeText/Create");
        var token = AntiforgeryToken(page);

        using var duplicateRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/IndexBody");
        duplicateRequest.Headers.Add("X-XSRF-TOKEN", token);
        duplicateRequest.Content = JsonContent.Create(new { Value = "api replacement" });
        using var duplicate = await _client.SendAsync(duplicateRequest);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);

        var json = JsonDocument.Parse(
            await duplicate.Content.ReadAsStreamAsync());
        Assert.True(json.RootElement.TryGetProperty("id", out var id));
        Assert.Equal(
            "api replacement",
            (await _client.GetFromJsonAsync<JsonElement>("/api/hometext/" +
                id.GetInt32())).GetProperty("value").GetString());

        using var emptyRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/IndexBody");
        emptyRequest.Headers.Add("X-XSRF-TOKEN", token);
        emptyRequest.Content = JsonContent.Create(new { Value = "" });
        using var empty = await _client.SendAsync(emptyRequest);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        using var missingRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/id/99999");
        missingRequest.Headers.Add("X-XSRF-TOKEN", token);
        missingRequest.Content = JsonContent.Create(
            new { Name = "IndexBody", Value = "missing" });
        using var missing = await _client.SendAsync(missingRequest);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var invalidNameRequest = new HttpRequestMessage(
            HttpMethod.Put, "/api/hometext/UnknownName");
        invalidNameRequest.Headers.Add("X-XSRF-TOKEN", token);
        invalidNameRequest.Content = JsonContent.Create(new { Value = "invalid" });
        using var invalidName = await _client.SendAsync(invalidNameRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidName.StatusCode);

        using var conflictRequest = new HttpRequestMessage(
            HttpMethod.Put, $"/api/hometext/id/{id.GetInt32()}");
        conflictRequest.Headers.Add("X-XSRF-TOKEN", token);
        conflictRequest.Content = JsonContent.Create(
            new { Name = "PrivacyBody", Value = "conflict" });
        using var conflict = await _client.SendAsync(conflictRequest);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        using var deleteRequest = new HttpRequestMessage(
            HttpMethod.Delete, $"/api/hometext/{id.GetInt32()}");
        deleteRequest.Headers.Add("X-XSRF-TOKEN", token);
        using var deleted = await _client.SendAsync(deleteRequest);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task AnonymousHomeTextManagementRedirectsToLogin()
    {
        var response = await _client.GetAsync("/HomeText");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Identity/Account/Login", response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task MoviesRoutesAreNoLongerAvailableToTheOwner()
    {
        await SignInAsync();

        using var response = await _client.GetAsync("/Movies");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RegistrationRedirectsToLogin()
    {
        var response = await _client.GetAsync("/Identity/Account/Register");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("/Login", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task RegistrationPostDoesNotCreateAnAccount()
    {
        var loginPage = await _client.GetStringAsync("/Identity/Account/Login");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "new@example.test",
            ["Input.Password"] = "Test-Password123!",
            ["Input.ConfirmPassword"] = "Test-Password123!",
            ["__RequestVerificationToken"] = AntiforgeryToken(loginPage)
        });

        using var response = await _client.PostAsync("/Identity/Account/Register", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("/Login", response.Headers.Location?.OriginalString);
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.Null(await users.FindByEmailAsync("new@example.test"));
    }

    [Fact]
    public async Task AuthenticatedUserCanAccessHomeTextManagement()
    {
        await SignInAsync();

        using var response = await _client.GetAsync("/HomeText");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnconfiguredConfirmedAccountCannotAccessHomeTextManagement()
    {
        await SignInAsync();
        var otherPassword = $"Test-{Guid.NewGuid():N}-Aa1!";
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var other = new IdentityUser
            {
                Id = "other-id",
                UserName = "other@example.test",
                Email = "other@example.test",
                EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(other, otherPassword)).Succeeded);
        }

        var authenticatedPage = await _client.GetStringAsync("/HomeText");
        using (var logoutForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AntiforgeryToken(authenticatedPage)
        }))
        using (var logout = await _client.PostAsync("/Identity/Account/Logout", logoutForm))
            Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        var loginPage = await _client.GetStringAsync("/Identity/Account/Login");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "other@example.test",
            ["Input.Password"] = otherPassword,
            ["__RequestVerificationToken"] = AntiforgeryToken(loginPage)
        });
        using var login = await _client.PostAsync("/Identity/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var response = await _client.GetAsync("/HomeText");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("/Identity/Account/AccessDenied",
            response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task ConfiguredEditorCanAccessHomeTextManagement()
    {
        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var editor = new IdentityUser
            {
                Id = "editor-id",
                UserName = "editor@example.test",
                Email = "editor@example.test",
                EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(editor, password)).Succeeded);
        }

        var loginPage = await _client.GetStringAsync("/Identity/Account/Login");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "editor@example.test",
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = AntiforgeryToken(loginPage)
        });
        using var login = await _client.PostAsync("/Identity/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var response = await _client.GetAsync("/HomeText");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ConfiguredEditorCannotAccessOwnerAccountManagement()
    {
        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var editor = new IdentityUser
            {
                Id = "editor-id",
                UserName = "editor@example.test",
                Email = "editor@example.test",
                EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(editor, password)).Succeeded);
        }

        var loginPage = await _client.GetStringAsync("/Identity/Account/Login");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "editor@example.test",
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = AntiforgeryToken(loginPage)
        });
        using var login = await _client.PostAsync("/Identity/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var response = await _client.GetAsync("/Identity/Account/Manage/Index");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.EndsWith("/Identity/Account/AccessDenied",
            response.Headers.Location?.AbsolutePath);
    }

    [Fact]
    public async Task AuthenticatedEditRequiresAntiforgeryToken()
    {
        await SignInAsync();
        int id;
        string? original;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            var item = await db.HomeText.SingleAsync(item => item.Name == HomeTextNames.IndexBody);
            id = item.Id;
            original = item.Value;
        }

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Id"] = id.ToString(),
            ["Name"] = nameof(HomeTextNames.IndexBody),
            ["Value"] = "unexpected edit"
        });
        using var response = await _client.PostAsync($"/HomeText/Edit/{id}", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using (var verification = _factory.Services.CreateScope())
        {
            var saved = await verification.ServiceProvider.GetRequiredService<SomeDbContext>()
                .HomeText.SingleAsync(item => item.Id == id);
            Assert.Equal(original, saved.Value);
        }

        var editPage = await _client.GetStringAsync($"/HomeText/Edit/{id}");
        using var validForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Id"] = id.ToString(),
            ["Name"] = nameof(HomeTextNames.IndexBody),
            ["Value"] = "authorized edit",
            ["__RequestVerificationToken"] = AntiforgeryToken(editPage)
        });
        using var validResponse = await _client.PostAsync($"/HomeText/Edit/{id}", validForm);
        Assert.Equal(HttpStatusCode.Redirect, validResponse.StatusCode);

        using var finalVerification = _factory.Services.CreateScope();
        var edited = await finalVerification.ServiceProvider.GetRequiredService<SomeDbContext>()
            .HomeText.SingleAsync(item => item.Id == id);
        Assert.Equal("authorized edit", edited.Value);
    }

    [Fact]
    public async Task DuplicateHomeTextCreateReplacesExistingValueButRejectsEmptyValue()
    {
        await SignInAsync();
        int id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            id = (await db.HomeText.SingleAsync(item => item.Name == HomeTextNames.IndexBody)).Id;
        }

        var createPage = await _client.GetStringAsync("/HomeText/Create");
        var token = AntiforgeryToken(createPage);
        using (var emptyForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = nameof(HomeTextNames.IndexBody),
            ["Value"] = "",
            ["__RequestVerificationToken"] = token
        }))
        using (var rejected = await _client.PostAsync("/HomeText/Create", emptyForm))
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        using (var verification = _factory.Services.CreateScope())
        {
            var db = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
            var item = await db.HomeText.SingleAsync(item => item.Name == HomeTextNames.IndexBody);
            Assert.Equal(id, item.Id);
            Assert.Equal("(home index body)", item.Value);
        }

        using var validForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = nameof(HomeTextNames.IndexBody),
            ["Value"] = "replacement",
            ["__RequestVerificationToken"] = token
        });
        using var response = await _client.PostAsync("/HomeText/Create", validForm);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var finalVerification = _factory.Services.CreateScope();
        var saved = await finalVerification.ServiceProvider.GetRequiredService<SomeDbContext>()
            .HomeText.SingleAsync(item => item.Name == HomeTextNames.IndexBody);
        Assert.Equal(id, saved.Id);
        Assert.Equal("replacement", saved.Value);
    }

    [Fact]
    public async Task HomeTextEditPreservesMultilineTextAndPublicPageEncodesHtml()
    {
        await SignInAsync();
        int id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            id = (await db.HomeText.SingleAsync(item => item.Name == HomeTextNames.IndexBody)).Id;
        }

        const string value = "First line\r\n<script>alert('example')</script>\r\n# literal & text";
        var editPage = await _client.GetStringAsync($"/HomeText/Edit/{id}");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Id"] = id.ToString(),
            ["Name"] = nameof(HomeTextNames.IndexBody),
            ["Value"] = value,
            ["__RequestVerificationToken"] = AntiforgeryToken(editPage)
        });
        using var response = await _client.PostAsync($"/HomeText/Edit/{id}", form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using (var verification = _factory.Services.CreateScope())
        {
            var db = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
            Assert.Equal(value, (await db.HomeText.SingleAsync(item => item.Id == id)).Value);
        }

        var home = await _client.GetStringAsync("/");
        var body = Regex.Match(home, "<pre>(.*?)</pre>", RegexOptions.Singleline);
        Assert.True(body.Success, "Home page did not contain the expected text.");
        Assert.DoesNotContain("<script>", body.Groups[1].Value);
        Assert.Equal(value, WebUtility.HtmlDecode(body.Groups[1].Value));
    }

    [Fact]
    public async Task HomeTextDeleteRequiresAntiforgeryAndRestoresPublicFallback()
    {
        await SignInAsync();
        int id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SomeDbContext>();
            id = (await db.HomeText.SingleAsync(item => item.Name == HomeTextNames.IndexBody)).Id;
        }

        using (var form = new FormUrlEncodedContent(new Dictionary<string, string>()))
        using (var rejected = await _client.PostAsync($"/HomeText/Delete/{id}", form))
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        using (var verification = _factory.Services.CreateScope())
        {
            var db = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
            Assert.True(await db.HomeText.AnyAsync(item => item.Id == id));
        }

        var deletePage = await _client.GetStringAsync($"/HomeText/Delete/{id}");
        using var validForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AntiforgeryToken(deletePage)
        });
        using var response = await _client.PostAsync($"/HomeText/Delete/{id}", validForm);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using (var verification = _factory.Services.CreateScope())
        {
            var db = verification.ServiceProvider.GetRequiredService<SomeDbContext>();
            Assert.False(await db.HomeText.AnyAsync(item => item.Id == id));
        }
        Assert.Contains("(undefined index/welcome body)", await _client.GetStringAsync("/"));
    }

    [Fact]
    public async Task AuthenticatorSetupGetCreatesKeyWhenAbsent()
    {
        await SignInAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var owner = await users.FindByEmailAsync("owner@example.test");
            Assert.NotNull(owner);
            Assert.Null(await users.GetAuthenticatorKeyAsync(owner));
        }

        using var response = await _client.GetAsync("/Identity/Account/Manage/EnableAuthenticator");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var verification = _factory.Services.CreateScope();
        var verifiedUsers = verification.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var saved = await verifiedUsers.FindByEmailAsync("owner@example.test");
        Assert.NotNull(saved);
        Assert.False(string.IsNullOrEmpty(await verifiedUsers.GetAuthenticatorKeyAsync(saved)));
    }

    [Fact]
    public async Task SignOutClearsBrowserCookieAndRejectsCopiedCookie()
    {
        var cookie = await SignInAsync();
        var page = await _client.GetStringAsync("/HomeText");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AntiforgeryToken(page)
        });

        using var logout = await _client.PostAsync("/Identity/Account/Logout", form);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        using var browserResponse = await _client.GetAsync("/HomeText");
        Assert.Equal(HttpStatusCode.Redirect, browserResponse.StatusCode);

        using var replayClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        using var replay = new HttpRequestMessage(HttpMethod.Get, "/HomeText");
        replay.Headers.Add("Cookie", cookie);
        using var replayResponse = await replayClient.SendAsync(replay);
        Assert.Equal(HttpStatusCode.Redirect, replayResponse.StatusCode);
    }

    [Fact]
    public async Task RecoveryCodeLoginRequiresPasswordAndConsumesCodeOnce()
    {
        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        string recoveryCode;
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser
            {
                Id = "owner-id",
                UserName = "owner@example.test",
                Email = "owner@example.test",
                EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
            recoveryCode = Assert.Single((await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 1))!);
        }

        async Task BeginSignIn()
        {
            var page = await _client.GetStringAsync("/Identity/Account/Login");
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Email"] = "owner@example.test",
                ["Input.Password"] = password,
                ["__RequestVerificationToken"] = AntiforgeryToken(page)
            });
            using var response = await _client.PostAsync("/Identity/Account/Login", form);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.EndsWith("/LoginWith2fa", new Uri(_client.BaseAddress!, response.Headers.Location!).AbsolutePath);
            using var protectedPage = await _client.GetAsync("/HomeText");
            Assert.Equal(HttpStatusCode.Redirect, protectedPage.StatusCode);
        }

        async Task<HttpResponseMessage> SubmitRecoveryCode(string code)
        {
            var page = await _client.GetStringAsync("/Identity/Account/LoginWithRecoveryCode");
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.RecoveryCode"] = code,
                ["__RequestVerificationToken"] = AntiforgeryToken(page)
            });
            return await _client.PostAsync("/Identity/Account/LoginWithRecoveryCode", form);
        }

        var initialPage = await _client.GetStringAsync("/Identity/Account/Login");
        using (var noPasswordForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.RecoveryCode"] = recoveryCode,
            ["__RequestVerificationToken"] = AntiforgeryToken(initialPage)
        }))
        using (var noPassword = await _client.PostAsync("/Identity/Account/LoginWithRecoveryCode", noPasswordForm))
            Assert.False(noPassword.IsSuccessStatusCode);
        using (var anonymous = await _client.GetAsync("/HomeText"))
            Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);

        await BeginSignIn();
        using (var invalid = await SubmitRecoveryCode("invalid-code"))
        {
            Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
            Assert.Contains("Invalid recovery code", await invalid.Content.ReadAsStringAsync());
        }
        using (var valid = await SubmitRecoveryCode(recoveryCode))
            Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
        var authenticatedPage = await _client.GetStringAsync("/HomeText");

        using var logoutForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = AntiforgeryToken(authenticatedPage)
        });
        using var logout = await _client.PostAsync("/Identity/Account/Logout", logoutForm);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        await BeginSignIn();
        using var reused = await SubmitRecoveryCode(recoveryCode);
        Assert.Equal(HttpStatusCode.OK, reused.StatusCode);
        Assert.Contains("Invalid recovery code", await reused.Content.ReadAsStringAsync());
        using var denied = await _client.GetAsync("/HomeText");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
    }

    [Fact]
    public async Task PasswordResetTokenIsSingleUseAndRequestsShareConfirmation()
    {
        var oldPassword = $"Test-{Guid.NewGuid():N}-Aa1!";
        var newPassword = $"Test-{Guid.NewGuid():N}-Aa1!";
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser
            {
                UserName = "owner@example.test",
                Email = "owner@example.test",
                EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(user, oldPassword)).Succeeded);
        }

        async Task<Uri> RequestReset(string email)
        {
            var page = await _client.GetStringAsync("/Identity/Account/ForgotPassword");
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Email"] = email,
                ["__RequestVerificationToken"] = AntiforgeryToken(page)
            });
            using var response = await _client.PostAsync("/Identity/Account/ForgotPassword", form);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return new Uri(_client.BaseAddress!, response.Headers.Location!);
        }

        var unknownLocation = await RequestReset("unknown@example.test");
        Assert.Empty(_emailSender.Messages);
        var knownLocation = await RequestReset("owner@example.test");
        Assert.Equal(unknownLocation.AbsolutePath, knownLocation.AbsolutePath);
        var message = Assert.Single(_emailSender.Messages);
        var link = Regex.Match(message, "href='([^']+)'");
        Assert.True(link.Success, "Reset message did not contain a link.");
        var resetUrl = new Uri(WebUtility.HtmlDecode(link.Groups[1].Value));
        var resetPage = await _client.GetStringAsync(resetUrl.PathAndQuery);
        var code = Regex.Match(resetPage, "name=\"Input.Code\"[^>]*value=\"([^\"]+)\"");
        Assert.True(code.Success, "Reset form did not contain a code.");

        async Task<HttpResponseMessage> ResetPassword(string password)
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Email"] = "owner@example.test",
                ["Input.Password"] = password,
                ["Input.ConfirmPassword"] = password,
                ["Input.Code"] = WebUtility.HtmlDecode(code.Groups[1].Value),
                ["__RequestVerificationToken"] = AntiforgeryToken(resetPage)
            });
            return await _client.PostAsync("/Identity/Account/ResetPassword", form);
        }

        using (var reset = await ResetPassword(newPassword))
            Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        using (var replay = await ResetPassword($"Test-{Guid.NewGuid():N}-Aa1!"))
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);

        using var verification = _factory.Services.CreateScope();
        var verifiedUsers = verification.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var saved = await verifiedUsers.FindByEmailAsync("owner@example.test");
        Assert.NotNull(saved);
        Assert.False(await verifiedUsers.CheckPasswordAsync(saved, oldPassword));
        Assert.True(await verifiedUsers.CheckPasswordAsync(saved, newPassword));
    }

    private async Task<string> SignInAsync()
    {
        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser
            {
                Id = "owner-id",
                UserName = "owner@example.test",
                Email = "owner@example.test",
                EmailConfirmed = true
            };
            var result = await users.CreateAsync(user, password);
            Assert.True(result.Succeeded);
        }

        var loginPage = await _client.GetStringAsync("/Identity/Account/Login");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "owner@example.test",
            ["Input.Password"] = password,
            ["__RequestVerificationToken"] = AntiforgeryToken(loginPage)
        });
        using var login = await _client.PostAsync("/Identity/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return login.Headers.GetValues("Set-Cookie")
            .First(value => value.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal))
            .Split(';')[0];
    }

    private static string AntiforgeryToken(string page)
    {
        var token = Regex.Match(page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(token.Success, "Form did not contain an antiforgery token.");
        return WebUtility.HtmlDecode(token.Groups[1].Value);
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            Messages.Enqueue(htmlMessage);
            return Task.CompletedTask;
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _identityDatabase.Dispose();
        _appDatabase.Dispose();
    }
}
