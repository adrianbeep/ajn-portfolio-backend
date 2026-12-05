using FluentAssertions;
using NUnit.Framework;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Api.Tests;

// Tests de la superficie de la sesion: que el token no viaje por el body y que
// haya un endpoint que diga quien esta autenticado.
[TestFixture]
public class SessionEndpointTests
{
    // El mismo placeholder que usa Api/appsettings.Testing.json, que es la
    // config que carga la app en el environment de tests.
    private const string JwtSecret = "EstaEsUnaClaveSuperSecretaDeAlMenos32CaracteresParaQueElJWTNoExplote!";
    private const string JwtIssuer = "AJNPortfolio";
    private const string JwtAudience = "AJNPortfolioAdmin";
    private const string BootstrapToken = "bootstrap-token-123";
    private const string Password = "Password123!";

    private ApiWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public void Setup()
    {
        _factory = new ApiWebApplicationFactory();
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private async Task<string> RegisterAndLoginAsync()
    {
        var email = $"session{Guid.NewGuid():N}@test.com";

        using var register = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        register.Content = JsonContent.Create(new { Email = email, Password = Password });
        register.Headers.Add("X-Bootstrap-Token", BootstrapToken);
        (await _client.SendAsync(register)).StatusCode.Should().Be(HttpStatusCode.OK);

        var login = await _client.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });
        login.StatusCode.Should().Be(HttpStatusCode.OK);

        return email;
    }

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    [Test]
    public async Task Me_WithValidSession_ReturnsEmailRoleAndExpiry()
    {
        var email = await RegisterAndLoginAsync();

        var response = await _client.GetAsync("/admin/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await BodyAsync(response);
        body.GetProperty("email").GetString().Should().Be(email);
        body.GetProperty("role").GetString().Should().Be("Admin");
        body.GetProperty("expiresAt").GetDateTime().Should().BeAfter(DateTime.UtcNow);
    }

    [Test]
    public async Task Me_NeverReturnsTheToken()
    {
        await RegisterAndLoginAsync();

        var response = await _client.GetAsync("/admin/auth/me");

        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("token");
        body.Should().NotContain("eyJ");
    }

    [Test]
    public async Task Me_WithoutSession_Returns401()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/admin/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

        var body = await BodyAsync(response);
        body.GetProperty("title").GetString().Should().Be("Auth.Unauthenticated");
    }

    [Test]
    public async Task Me_WithTamperedCookie_Returns401()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/admin/auth/me");
        request.Headers.Add("Cookie", "auth_token=esto-no-es-un-jwt");

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Me_WithExpiredCookie_Returns401()
    {
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/admin/auth/me");
        request.Headers.Add("Cookie", $"auth_token={ExpiredToken("caducado@test.com")}");

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Login_ResponseDoesNotContainTheToken()
    {
        var email = $"notoken{Guid.NewGuid():N}@test.com";

        using var register = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        register.Content = JsonContent.Create(new { Email = email, Password = Password });
        register.Headers.Add("X-Bootstrap-Token", BootstrapToken);
        await _client.SendAsync(register);

        var login = await _client.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });

        login.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await BodyAsync(login);
        body.TryGetProperty("token", out _).Should().BeFalse();
        body.GetProperty("expiresAt").GetDateTime().Should().BeAfter(DateTime.UtcNow);

        // Y la cookie sigue ahi, que es la unica via por la que viaja el token.
        login.Headers.Contains("Set-Cookie").Should().BeTrue();
    }

    [Test]
    public async Task Register_ResponseDoesNotContainTheToken()
    {
        var email = $"notokenreg{Guid.NewGuid():N}@test.com";

        using var register = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        register.Content = JsonContent.Create(new { Email = email, Password = Password });
        register.Headers.Add("X-Bootstrap-Token", BootstrapToken);

        var response = await _client.SendAsync(register);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await BodyAsync(response);
        body.TryGetProperty("token", out _).Should().BeFalse();
        body.GetProperty("expiresAt").GetDateTime().Should().BeAfter(DateTime.UtcNow);
    }

    [Test]
    public async Task Unauthenticated401_IsProblemJsonEvenWhenTheClientAsksForHtml()
    {
        // El 401 lo escribe la API y no el ProblemDetailsService del framework:
        // el del framework respeta el header Accept y con "Accept: text/html"
        // escribia text/plain en vez de application/problem+json.
        await using var factory = new ApiWebApplicationFactory();
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/admin/projects");
        request.Headers.Add("Accept", "text/html");

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    // Un JWT con la firma correcta pero vencido: es lo que el browser tiene
    // guardado cuando la sesion expiro.
    private static string ExpiredToken(string email)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: JwtIssuer,
            audience: JwtAudience,
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
                new Claim(JwtRegisteredClaimNames.Email, email),
                new Claim("role", "Admin")
            },
            notBefore: DateTime.UtcNow.AddHours(-2),
            expires: DateTime.UtcNow.AddHours(-1),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
