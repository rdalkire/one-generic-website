using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StarterApp.Data;
using LibForBlog.BlogModels;
using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using StarterApp.Authorization;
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
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ContentEditors", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
            contentEditorOptions.IsEditor(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value));
    });
    options.AddPolicy("PrimaryOwner", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireAssertion(context =>
            contentEditorOptions.IsPrimaryOwner(
                context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value));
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

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddOpenApi();

var app = builder.Build();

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

app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();;

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();
app.MapOpenApi();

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

app.Run();

public sealed record HomeTextWriteRequest(string Value);
public sealed record HomeTextEditRequest(string Name, string Value);
