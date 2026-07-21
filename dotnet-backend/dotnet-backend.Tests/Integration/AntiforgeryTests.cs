using System.Net;
using System.Net.Http.Json;
using GameRetrospective.Api.Contracts;
using GameRetrospective.Api.Services.Auth;

namespace GameRetrospective.Api.Tests.Integration;

public sealed class AntiforgeryTests(AuthWebApplicationFactory factory)
    : IClassFixture<AuthWebApplicationFactory>
{
    [Fact]
    public async Task GetCsrf_ReturnsRequestTokenAndPairedCookie_AndUnsafeRequestRequiresThem()
    {
        using var client = factory.CreateCookieClient();

        using var tokenResponse = await client.GetAsync("/api/auth/csrf");

        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var body = await tokenResponse.Content.ReadFromJsonAsync<CsrfTokenBody>();
        Assert.False(string.IsNullOrWhiteSpace(body?.RequestToken));

        var pairedCookie = AuthWebApplicationFactory.GetSetCookie(
            tokenResponse,
            AuthConstants.AntiforgeryCookieName);
        Assert.NotNull(pairedCookie);
        Assert.Contains("; secure", pairedCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; httponly", pairedCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("; samesite=strict", pairedCookie, StringComparison.OrdinalIgnoreCase);

        using var unsafeClient = factory.CreateCookieClient();
        using var unsafeResponse = await unsafeClient.PostAsJsonAsync("/api/auth/csrf", new { });

        Assert.Equal(HttpStatusCode.BadRequest, unsafeResponse.StatusCode);
        var problem = await unsafeResponse.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal(ApiProblemCodes.AntiforgeryValidationFailed, problem?.Code);

        for (var requestNumber = 2; requestNumber <= 10; requestNumber++)
        {
            using var allowedResponse = await client.GetAsync("/api/auth/csrf");
            Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        }

        using var limitedResponse = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.TooManyRequests, limitedResponse.StatusCode);
        var limitedProblem = await limitedResponse.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal(ApiProblemCodes.RateLimitExceeded, limitedProblem?.Code);
    }

    private sealed record CsrfTokenBody(string RequestToken);

    private sealed record ProblemBody(string Code);
}
