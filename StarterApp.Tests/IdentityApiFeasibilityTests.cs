using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StarterApp.Data;

namespace StarterApp.Tests;

public sealed class IdentityApiFeasibilityTests
{
    [Fact]
    public async Task TerminalAuthenticationAndCookieWriteFeasibility()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development"
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<SomeIdDbContext>(options => options.UseSqlite(connection));
        builder.Services.AddIdentityApiEndpoints<IdentityUser>()
            .AddEntityFrameworkStores<SomeIdDbContext>();
        builder.Services.Configure<SecurityStampValidatorOptions>(options =>
            options.ValidationInterval = TimeSpan.Zero);
        builder.Services.AddAuthorization();
        builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

        await using var app = builder.Build();
        var writes = 0;
        var identity = app.MapGroup("/identity");
        identity.AddEndpointFilter(async (context, next) =>
            context.HttpContext.Request.Path.StartsWithSegments("/identity/register", StringComparison.OrdinalIgnoreCase)
                ? Results.NotFound()
                : await next(context));
        identity.MapIdentityApi<IdentityUser>();
        app.MapGet("/content", () => Results.Ok()).RequireAuthorization();
        app.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Text(antiforgery.GetAndStoreTokens(context).RequestToken)).RequireAuthorization();
        app.MapPost("/content", async (HttpContext context, IAntiforgery antiforgery, ILoggerFactory loggerFactory) =>
        {
            try
            {
                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                loggerFactory.CreateLogger("IdentityApiFeasibility")
                    .LogWarning("Antiforgery validation failed.");
                return Results.BadRequest();
            }
            Interlocked.Increment(ref writes);
            return Results.NoContent();
        }).RequireAuthorization();
        await app.StartAsync();

        var password = $"Test-{Guid.NewGuid():N}-Aa1!";
        string[] recoveryCodes;
        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<SomeIdDbContext>().Database.MigrateAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser
            {
                UserName = "owner@example.test",
                Email = "owner@example.test",
                EmailConfirmed = true
            };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.ResetAuthenticatorKeyAsync(user)).Succeeded);
            Assert.True((await users.SetTwoFactorEnabledAsync(user, true)).Succeeded);
            recoveryCodes = (await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 2))!.ToArray();
            Assert.Equal(2, recoveryCodes.Length);
        }

        using var client = app.GetTestClient();
        foreach (var path in new[] { "/identity/register", "/identity/register/", "/IDENTITY/REGISTER" })
        {
            var registration = await client.PostAsJsonAsync(path,
                new { email = "other@example.test", password });
            Assert.Equal(HttpStatusCode.NotFound, registration.StatusCode);
        }

        var anonymous = await client.GetAsync("/content");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var withoutSecondFactor = await client.PostAsJsonAsync("/identity/login",
            new { email = "owner@example.test", password });
        Assert.Equal(HttpStatusCode.Unauthorized, withoutSecondFactor.StatusCode);

        var login = await client.PostAsJsonAsync("/identity/login",
            new { email = "owner@example.test", password, twoFactorRecoveryCode = recoveryCodes[0] });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var payload = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var token = payload.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrEmpty(token));

        using var request = new HttpRequestMessage(HttpMethod.Get, "/content");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var authorized = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);

        var cookieLogin = await client.PostAsJsonAsync("/identity/login?useCookies=true",
            new { email = "owner@example.test", password, twoFactorRecoveryCode = recoveryCodes[1] });
        Assert.Equal(HttpStatusCode.OK, cookieLogin.StatusCode);
        var cookie = cookieLogin.Headers.GetValues("Set-Cookie")
            .First(value => value.StartsWith(".AspNetCore.Identity.Application=", StringComparison.Ordinal))
            .Split(';')[0];
        using var cookieRequest = new HttpRequestMessage(HttpMethod.Get, "/content");
        cookieRequest.Headers.Add("Cookie", cookie);
        var cookieAuthorized = await client.SendAsync(cookieRequest);
        Assert.Equal(HttpStatusCode.OK, cookieAuthorized.StatusCode);

        using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, "/antiforgery");
        tokenRequest.Headers.Add("Cookie", cookie);
        using var tokenResponse = await client.SendAsync(tokenRequest);
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var csrfCookie = tokenResponse.Headers.GetValues("Set-Cookie")
            .First(value => value.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal))
            .Split(';')[0];
        var csrfToken = await tokenResponse.Content.ReadAsStringAsync();
        Assert.False(string.IsNullOrEmpty(csrfToken));

        using var missingCsrfRequest = new HttpRequestMessage(HttpMethod.Post, "/content");
        missingCsrfRequest.Headers.Add("Cookie", $"{cookie}; {csrfCookie}");
        using var missingCsrfResponse = await client.SendAsync(missingCsrfRequest);
        Assert.Equal(HttpStatusCode.BadRequest, missingCsrfResponse.StatusCode);
        Assert.Equal(0, writes);

        using var invalidCsrfRequest = new HttpRequestMessage(HttpMethod.Post, "/content");
        invalidCsrfRequest.Headers.Add("Cookie", $"{cookie}; {csrfCookie}");
        invalidCsrfRequest.Headers.Add("X-CSRF-TOKEN", "invalid");
        using var invalidCsrfResponse = await client.SendAsync(invalidCsrfRequest);
        Assert.Equal(HttpStatusCode.BadRequest, invalidCsrfResponse.StatusCode);
        Assert.Equal(0, writes);

        using var validCsrfRequest = new HttpRequestMessage(HttpMethod.Post, "/content");
        validCsrfRequest.Headers.Add("Cookie", $"{cookie}; {csrfCookie}");
        validCsrfRequest.Headers.Add("X-CSRF-TOKEN", csrfToken);
        using var validCsrfResponse = await client.SendAsync(validCsrfRequest);
        Assert.Equal(HttpStatusCode.NoContent, validCsrfResponse.StatusCode);
        Assert.Equal(1, writes);

        using (var scope = app.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var owner = await users.FindByEmailAsync("owner@example.test");
            Assert.NotNull(owner);
            Assert.True((await users.UpdateSecurityStampAsync(owner)).Succeeded);
        }

        using var staleCookieRequest = new HttpRequestMessage(HttpMethod.Get, "/content");
        staleCookieRequest.Headers.Add("Cookie", cookie);
        using var staleCookie = await client.SendAsync(staleCookieRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, staleCookie.StatusCode);
        using var staleBearerRequest = new HttpRequestMessage(HttpMethod.Get, "/content");
        staleBearerRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var staleBearer = await client.SendAsync(staleBearerRequest);
        Assert.Equal(HttpStatusCode.OK, staleBearer.StatusCode);
    }
}
