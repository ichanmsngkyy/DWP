using System.Net.Http.Json;
using System.Security.Cryptography;
using GameRetrospective.Api.Data;
using GameRetrospective.Api.Services.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GameRetrospective.Api.Tests.Integration;

public sealed class AuthWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string databaseName = $"GameRetrospectiveTests_{Guid.NewGuid():N}";
    private readonly string hashKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    private bool started;

    public ManualTimeProvider Time { get; } = new(DateTimeOffset.Parse("2026-07-21T12:00:00Z"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:ApplicationDb"] = ConnectionString,
                [$"{AuthSecurityOptions.SectionName}:LoginIdentifierHashKey"] = hashKey
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });
    }

    public HttpClient CreateCookieClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });
        started = true;
        return client;
    }

    public async Task<AntiforgeryToken> GetAntiforgeryTokenAsync(
        HttpClient client,
        CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync("/api/auth/csrf", cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<CsrfTokenBody>(cancellationToken)
            ?? throw new InvalidOperationException("The CSRF response body was empty.");
        var cookie = GetSetCookie(response, AuthConstants.AntiforgeryCookieName) ?? string.Empty;

        return new AntiforgeryToken(body.RequestToken, cookie);
    }

    public static HttpRequestMessage CreateAntiforgeryRequest(
        HttpMethod method,
        string uri,
        AntiforgeryToken token,
        HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, uri) { Content = content };
        request.Headers.Add(AuthConstants.AntiforgeryHeaderName, token.RequestToken);
        return request;
    }

    public static string? GetSetCookie(HttpResponseMessage response, string cookieName)
    {
        return response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(value => value.StartsWith($"{cookieName}=", StringComparison.Ordinal))
            : null;
    }

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        try
        {
            if (started)
            {
                using var scope = Services.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await dbContext.Database.EnsureDeletedAsync();
            }
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    private string ConnectionString =>
        $"Server=(localdb)\\ProjectModels;Database={databaseName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    private sealed record CsrfTokenBody(string RequestToken);
}

public sealed record AntiforgeryToken(string RequestToken, string Cookie);

public sealed class ManualTimeProvider(DateTimeOffset initialUtc) : TimeProvider
{
    private DateTimeOffset utcNow = initialUtc;

    public override DateTimeOffset GetUtcNow() => utcNow;

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration));
        }

        utcNow += duration;
    }
}
