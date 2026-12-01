using FluentAssertions;
using NUnit.Framework;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.Tests;

// Tests de los atributos de la cookie auth_token.
//
// El caso que importa: la cookie tiene que salir con Secure cuando el browser va por
// https, y sin Secure cuando va por http. La app decide eso con Request.IsHttps, que
// detras de un proxy que termina TLS (Render) es false salvo que UseForwardedHeaders
// reporte el esquema real.
[TestFixture]
public class AuthCookieTests
{
    private const string BootstrapToken = "bootstrap-token-123";
    private const string Password = "Password123!";

    private ApiWebApplicationFactory _factory = null!;
    private HttpClient _httpClient = null!;
    private HttpClient _httpsClient = null!;

    [SetUp]
    public void Setup()
    {
        _factory = new ApiWebApplicationFactory();
        _httpClient = _factory.CreateClient();
        _httpsClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
    }

    [TearDown]
    public void TearDown()
    {
        _httpClient.Dispose();
        _httpsClient.Dispose();
        _factory.Dispose();
    }

    private async Task<string> RegisterAdminAsync(HttpClient client)
    {
        var email = $"cookie{Guid.NewGuid()}@test.com";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        request.Content = JsonContent.Create(new { Email = email, Password = Password });
        request.Headers.Add("X-Bootstrap-Token", BootstrapToken);

        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return email;
    }

    private static string ReadSetCookie(HttpResponseMessage response)
    {
        response.Headers.TryGetValues("Set-Cookie", out var values).Should().BeTrue();
        return values!.Single();
    }

    [Test]
    public async Task Login_OverHttp_SetsAuthCookieWithoutSecure()
    {
        var email = await RegisterAdminAsync(_httpClient);

        var response = await _httpClient.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var setCookie = ReadSetCookie(response);
        setCookie.Should().StartWith("auth_token=");
        setCookie.Should().Contain("path=/");
        setCookie.Should().Contain("httponly");
        setCookie.Should().Contain("samesite=strict");
        setCookie.Should().NotContain("secure");
    }

    [Test]
    public async Task Login_OverHttps_SetsAuthCookieWithSecure()
    {
        var email = await RegisterAdminAsync(_httpsClient);

        var response = await _httpsClient.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var setCookie = ReadSetCookie(response);
        setCookie.Should().StartWith("auth_token=");
        setCookie.Should().Contain("path=/");
        setCookie.Should().Contain("httponly");
        setCookie.Should().Contain("samesite=strict");
        setCookie.Should().Contain("secure");
    }

    [Test]
    public async Task Login_WithForwardedProtoHttps_SetsAuthCookieWithSecure()
    {
        var email = await RegisterAdminAsync(_httpClient);

        // Asi llega el request desde el edge de Render: el browser va por https, el
        // contenedor recibe http plano, y el esquema viaja en X-Forwarded-Proto.
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/login");
        request.Content = JsonContent.Create(new { Email = email, Password = Password });
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await _httpClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var setCookie = ReadSetCookie(response);
        setCookie.Should().Contain("secure");
    }

    [Test]
    public async Task Logout_SetsCookieWithTheSamePathAndSecure()
    {
        var email = await RegisterAdminAsync(_httpsClient);
        await _httpsClient.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });

        var logout = await _httpsClient.PostAsync("/admin/auth/logout", null);
        logout.StatusCode.Should().Be(HttpStatusCode.OK);

        var setCookie = ReadSetCookie(logout);
        setCookie.Should().StartWith("auth_token=;");
        setCookie.Should().Contain("path=/");
        setCookie.Should().Contain("secure");
    }

    [Test]
    public async Task Register_SetsAuthCookieWithPathAndSecure()
    {
        var email = $"cookie{Guid.NewGuid()}@test.com";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        request.Content = JsonContent.Create(new { Email = email, Password = Password });
        request.Headers.Add("X-Bootstrap-Token", BootstrapToken);

        var response = await _httpsClient.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var setCookie = ReadSetCookie(response);
        setCookie.Should().StartWith("auth_token=");
        setCookie.Should().Contain("path=/");
        setCookie.Should().Contain("httponly");
        setCookie.Should().Contain("samesite=strict");
        setCookie.Should().Contain("secure");
    }

    [Test]
    public async Task Login_InProductionEnvironment_OverHttp_SetsAuthCookieWithoutSecure()
    {
        // docker-compose.yml corre la app con ASPNETCORE_ENVIRONMENT=Production sobre
        // http://localhost:8080. Ahi la cookie NO puede llevar Secure: el browser
        // rechaza una cookie Secure que viene de un origen http, el login se rompe en
        // silencio y no hay 401 que lo explique.
        await using var factory = new ApiWebApplicationFactory("Production");
        using var client = factory.CreateClient();

        var email = await RegisterAdminAsync(client);

        var response = await client.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        ReadSetCookie(response).Should().NotContain("secure");
    }

    [Test]
    public async Task Login_ThenAdminCall_WithCookie_Returns200()
    {
        var email = await RegisterAdminAsync(_httpClient);
        await _httpClient.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });

        var admin = await _httpClient.GetAsync("/admin/projects");
        admin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task Logout_ThenAdminCall_Returns401()
    {
        var email = await RegisterAdminAsync(_httpClient);
        await _httpClient.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });
        await _httpClient.PostAsync("/admin/auth/logout", null);

        var admin = await _httpClient.GetAsync("/admin/projects");
        admin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
