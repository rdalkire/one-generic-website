using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StarterApp.Data;
using LibForBlog.BlogModels;
using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using StarterApp.Authorization;
using StarterApp.Configuration;
using Core.Identity;
using Microsoft.Extensions.FileProviders;
using Core.Blog;
using StarterApp.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

Console.WriteLine("Assembly name: "+ Assembly.GetExecutingAssembly().FullName);

Console.WriteLine("Environment.CurrentDirectory: "+ 
    Environment.CurrentDirectory);


/* if(builder.Environment.IsDevelopment())
{ */
    builder.Services.AddDbContext<SomeDbContext>(options =>
        options.UseSqlite(
            builder.Configuration.GetConnectionString("SomeDbContext") ?? 
            throw new InvalidOperationException(
                "DEV Connection string 'SomeDbContext' not found.")));
    
    // Post-ID-Scaffold
    builder.Services.AddDbContext<SomeIdDbContext>(options =>
        options.UseSqlite(
            builder.Configuration.GetConnectionString(
                "SomeIdDbContextConnection") ?? 
            throw new InvalidOperationException(
                "DEV Connection string 'SomeIdDbContextConnection' not found.")));
                
/* }
else
{
    builder.Services.AddDbContext<SomeDbContext>(
        options => options.UseSqlServer(
            builder.Configuration
                .GetConnectionString("ProductionSomeDbContext") ?? 
            throw new InvalidOperationException(
                "PROD Connection string 'SomeDbContext' not found.")
        )
    );

    // [ ] 1025 Add something for the IdDbContext for PROD
} */

builder.Services.AddDefaultIdentity<IdentityUser>(options => options.SignIn.RequireConfirmedAccount = true)
    .AddEntityFrameworkStores<SomeIdDbContext>();

var cookieSecurePolicy = builder.Environment.IsDevelopment()
    ? CookieSecurePolicy.SameAsRequest
    : CookieSecurePolicy.Always;

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});

var contentEditorOptions = builder.Configuration
    .GetSection(ContentEditorOptions.SectionName)
    .Get<ContentEditorOptions>() ?? new ContentEditorOptions();
contentEditorOptions.Validate();
builder.Services.AddSingleton(contentEditorOptions);
builder.Services.AddSingleton<IApplicationPrincipalResolver>(
    new ApplicationPrincipalResolver(
        contentEditorOptions.PrimaryOwnerId!,
        new HashSet<string>(
            contentEditorOptions.EditorIds,
            StringComparer.Ordinal)));
builder.Services.AddScoped<IAuthorizationHandler,
    ApplicationPrincipalAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ContentEditors", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.Requirements.Add(new ApplicationPrincipalRequirement(
            ApplicationRole.PrimaryOwner,
            ApplicationRole.ContentEditor));
    });
    options.AddPolicy("PrimaryOwner", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.Requirements.Add(new ApplicationPrincipalRequirement(
            ApplicationRole.PrimaryOwner));
    });
});

builder.Services.AddRazorPages()
    .AddRazorPagesOptions(options =>
    {
        options.Conventions.AuthorizeAreaFolder(
            "Identity", "/Account/Manage", "PrimaryOwner");
        options.Conventions.AuthorizeFolder(
            "/Identity/Account/Manage", "PrimaryOwner");
    });

builder.Services.AddScoped<IHomeTextStore, EfHomeTextStore>();
builder.Services.Configure<PublicUiOptions>(
    builder.Configuration.GetSection(PublicUiOptions.SectionName));
builder.Services.AddSingleton(builder.Configuration
    .GetSection(PublicUiOptions.SectionName)
    .Get<PublicUiOptions>() ?? new PublicUiOptions());

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddOpenApi();

var app = builder.Build();

app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception exception)
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
            throw;

        var logger = context.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("ApiStorage");
        logger.LogError(exception,
            "API operation failed. TraceId={TraceId}",
            context.TraceIdentifier);
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(
            new
            {
                type = "https://httpstatuses.com/503",
                title = "Service unavailable",
                status = 503,
                detail = "The requested operation could not be completed.",
                traceId = context.TraceIdentifier
            },
            options: null,
            contentType: "application/problem+json",
            cancellationToken: context.RequestAborted);
    }
});

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    SeedData.Initialize(services);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    
    // The default HSTS value is 30 days. You may want to change this for 
    // production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Instead, using a reverse proxy to deal with SSL
// [ ] 5000  Maybe keep this, UseHttpsRedirection() in place for DEV
// app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();;

app.UseAuthorization();

app.MapRazorPages();
app.MapOpenApi();

app.MapGet("/api/public-ui", (PublicUiOptions options) =>
    Results.Ok(new
    {
        showSignInLink = options.ShowSignInLink
    }));

app.MapGet("/api/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
{
    var token = antiforgery.GetAndStoreTokens(context);
    return Results.Ok(new { token = token.RequestToken });
}).AllowAnonymous();

app.MapGet("/api/account/status", (HttpContext context) =>
{
    var accountId = context.User.FindFirst(
        System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    var userName = context.User.Identity?.IsAuthenticated == true
        ? context.User.Identity.Name
        : null;
    return Results.Ok(new
    {
        signedIn = context.User.Identity?.IsAuthenticated == true,
        accountId,
        userName
    });
});

app.MapPost("/api/account/login", async (
    HttpContext context,
    AccountLoginRequest request,
    SignInManager<IdentityUser> signInManager,
    IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(context);
    if (string.IsNullOrWhiteSpace(request.Email) ||
        string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest(new { error = "Email and password are required." });

    var result = await signInManager.PasswordSignInAsync(
        request.Email.Trim(),
        request.Password,
        isPersistent: false,
        lockoutOnFailure: false);
    if (result.RequiresTwoFactor)
        return Results.Accepted("/api/account/two-factor",
            new { requiresTwoFactor = true });
    if (result.Succeeded)
        return Results.NoContent();
    if (result.IsLockedOut)
        return Results.StatusCode(StatusCodes.Status423Locked);
    return Results.Unauthorized();
}).AllowAnonymous();

app.MapPost("/api/account/logout", async (
    HttpContext context,
    SignInManager<IdentityUser> signInManager,
    IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(context);
    await signInManager.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();

app.MapGet("/api/content", (IHomeTextStore store) =>
{
    string? Value(HomeTextName name) => store.Read(name)?.Value;
    return Results.Ok(new
    {
        SiteName = Value(HomeTextName.SiteName),
        IndexBody = Value(HomeTextName.IndexBody),
        PrivacyBody = Value(HomeTextName.PrivacyBody)
    });
});

var contentApi = app.MapGroup("/api/hometext")
    .RequireAuthorization("ContentEditors");

contentApi.MapGet("/", (IHomeTextStore store) =>
    Results.Ok(store.List().Select(record => new
    {
        record.Id,
        Name = record.Name.ToString(),
        record.Value
    })));

contentApi.MapGet("/{id:int}", (int id, IHomeTextStore store) =>
{
    var record = store.Read(id);
    return record is null
        ? Results.NotFound()
        : Results.Ok(new
        {
            record.Id,
            Name = record.Name.ToString(),
            record.Value
        });
});

contentApi.MapPut("/{name}", async (
    HttpContext httpContext,
    string name,
    HomeTextWriteRequest request,
    IHomeTextStore store,
    IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(httpContext);
    if (!Enum.TryParse<HomeTextName>(name, true, out var parsed) ||
        !Enum.IsDefined(parsed))
        return Results.BadRequest(new { error = "Invalid name." });

    var result = new CreateOrReplaceHomeText(store).Execute(
        new CreateOrReplaceHomeTextRequest(parsed, request.Value));
    if (!result.Succeeded)
        return Results.BadRequest(new { error = result.Error.ToString() });

    var record = result.Value!;
    return Results.Ok(new
    {
        record.Id,
        Name = record.Name.ToString(),
        record.Value
    });
});

contentApi.MapPut("/id/{id:int}", async (
    HttpContext httpContext,
    int id,
    HomeTextEditRequest request,
    IHomeTextStore store,
    IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(httpContext);
    if (!Enum.TryParse<HomeTextName>(request.Name, true, out var parsed) ||
        !Enum.IsDefined(parsed))
        return Results.BadRequest(new { error = "Invalid name." });

    var result = new EditHomeText(store).Execute(
        new EditHomeTextRequest(id, parsed, request.Value));
    return result.Error switch
    {
        HomeTextValidationError.NotFound => Results.NotFound(),
        HomeTextValidationError.NameConflict =>
            Results.Conflict(new { error = "NameConflict" }),
        null => Results.Ok(new
        {
            result.Value!.Id,
            Name = result.Value.Name.ToString(),
            result.Value.Value
        }),
        _ => Results.BadRequest(new { error = result.Error.ToString() })
    };
});

contentApi.MapDelete("/{id:int}", async (
    HttpContext httpContext,
    int id,
    IHomeTextStore store,
    IAntiforgery antiforgery) =>
{
    await antiforgery.ValidateRequestAsync(httpContext);
    var result = new DeleteHomeText(store).Execute(id);
    return result.Succeeded ? Results.NoContent() : Results.NotFound();
});

app.MapFallback(async (HttpContext context) =>
{
    if (!HttpMethods.IsGet(context.Request.Method))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var path = context.Request.Path.Value ?? "/";
    if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/openapi/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/Identity/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/Movies", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/Movies/", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/react", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/react/", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    if (Path.HasExtension(path))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var indexPath = Path.Combine(app.Environment.WebRootPath, "index.html");
    if (!File.Exists(indexPath))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html";
    await context.Response.SendFileAsync(indexPath);
});

app.Run();

public sealed record HomeTextWriteRequest(string Value);
public sealed record HomeTextEditRequest(string Name, string Value);
public sealed record AccountLoginRequest(string Email, string Password);

public partial class Program;
