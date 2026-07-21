using System.Threading.RateLimiting;
using GameRetrospective.Api.Contracts;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Middleware;
using GameRetrospective.Api.Models;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>((services, options) =>
{
    var connectionString = services.GetRequiredService<IConfiguration>()
        .GetConnectionString("ApplicationDb")
        ?? throw new InvalidOperationException("Connection string 'ApplicationDb' is required.");
    options.UseSqlServer(connectionString);
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();

var authSecurityOptions = builder.Services
    .AddOptions<AuthSecurityOptions>()
    .Bind(builder.Configuration.GetSection(AuthSecurityOptions.SectionName));

if (!builder.Environment.IsEnvironment("Testing"))
{
    authSecurityOptions.Validate(
        options => AuthSecurityOptions.HasValidLoginIdentifierHashKey(options.LoginIdentifierHashKey),
        $"{AuthSecurityOptions.SectionName}:LoginIdentifierHashKey must be a base64-encoded key of at least 32 bytes.")
        .ValidateOnStart();
}

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredUniqueChars = 1;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = AuthConstants.AuthenticationCookieName;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.Path = "/";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.Events = new CookieAuthenticationEvents
    {
        OnValidatePrincipal = ValidateSecurityStampAsync,
        OnRedirectToLogin = context => WriteAuthenticationProblemAsync(
            context.HttpContext,
            StatusCodes.Status401Unauthorized,
            "Authentication is required.",
            ApiProblemCodes.Unauthorized),
        OnRedirectToAccessDenied = context => WriteAuthenticationProblemAsync(
            context.HttpContext,
            StatusCodes.Status403Forbidden,
            "Access is forbidden.",
            ApiProblemCodes.Forbidden)
    };
});
builder.Services.AddOptions<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme)
    .Configure<TimeProvider>((options, timeProvider) => options.TimeProvider = timeProvider);

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.Zero);

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = AuthConstants.AntiforgeryCookieName;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.Path = "/";
    options.HeaderName = AuthConstants.AntiforgeryHeaderName;
});

builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy(AuthConstants.AuthorPolicy, policy => policy.RequireRole(AuthConstants.AuthorRole))
    .AddPolicy(AuthConstants.AdminPolicy, policy => policy.RequireRole(AuthConstants.AdminRole));

builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(AuthConstants.CsrfRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            ApiProblemCodes.Create(
                StatusCodes.Status429TooManyRequests,
                "Too many requests.",
                ApiProblemCodes.RateLimitExceeded,
                context.HttpContext.Request.Path),
            cancellationToken: cancellationToken);
    };
});

builder.Services.AddScoped<IdentitySeedService>();
builder.Services.AddScoped<ISecurityAuditService, SecurityAuditService>();
builder.Services.AddScoped<ILoginThrottleService, LoginThrottleService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = new Microsoft.AspNetCore.Mvc.ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Instance = context.HttpContext.Request.Path
        };
        problem.Extensions["code"] = ApiProblemCodes.ValidationFailed;
        return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(problem);
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<ApiAntiforgeryMiddleware>();
app.UseAuthorization();
app.MapControllers();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await dbContext.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<IdentitySeedService>().SeedAsync();
}

await app.RunAsync();

static Task WriteAuthenticationProblemAsync(HttpContext context, int status, string title, string code)
{
    context.Response.StatusCode = status;
    return context.Response.WriteAsJsonAsync(
        ApiProblemCodes.Create(status, title, code, context.Request.Path),
        cancellationToken: context.RequestAborted);
}

static async Task ValidateSecurityStampAsync(CookieValidatePrincipalContext context)
{
    var signInManager = context.HttpContext.RequestServices
        .GetRequiredService<SignInManager<ApplicationUser>>();
    if (await signInManager.ValidateSecurityStampAsync(context.Principal) is not null)
    {
        return;
    }

    context.RejectPrincipal();
    await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
}

public partial class Program;
