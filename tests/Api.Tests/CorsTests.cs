using FluentAssertions;
using NUnit.Framework;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.Tests;

// Tests de la politica CORS.
//
// La API autentica con la cookie auth_token, asi que el CORS no es decorativo:
// AllowCredentials exige un origen concreto, y sin el header X-Bootstrap-Token el
// register desde el browser no pasa el preflight. Los nombres de los dos tests
// principales son los que el roadmap ya habia reservado (roadmap-implementacion.md,
// linea 1449-1450).
[TestFixture]
public class CorsTests
{
    private const string AllowedOrigin = "http://localhost:3000";
    private const string DisallowedOrigin = "http://localhost:9999";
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

    private static HttpRequestMessage Request(HttpMethod method, string path, string origin)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Origin", origin);
        return request;
    }

    private async Task<string> RegisterAndLoginAsync(HttpClient client)
    {
        var email = $"cors{Guid.NewGuid():N}@test.com";

        using var register = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        register.Content = JsonContent.Create(new { Email = email, Password = Password });
        register.Headers.Add("X-Bootstrap-Token", BootstrapToken);
        (await client.SendAsync(register)).StatusCode.Should().Be(HttpStatusCode.OK);

        using var login = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/login");
        login.Content = JsonContent.Create(new { Email = email, Password = Password });
        (await client.SendAsync(login)).StatusCode.Should().Be(HttpStatusCode.OK);

        return email;
    }

    [Test]
    public async Task Cors_AllowedOrigin_AllowsRequest()
    {
        using var request = Request(HttpMethod.Get, "/projects", AllowedOrigin);
        var response = await _client.SendAsync(request);

        response.Headers.GetValues("Access-Control-Allow-Origin")
            .Should().ContainSingle().Which.Should().Be(AllowedOrigin);
    }

    [Test]
    public async Task Cors_DisallowedOrigin_BlocksRequest()
    {
        using var request = Request(HttpMethod.Get, "/projects", DisallowedOrigin);
        var response = await _client.SendAsync(request);

        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    [Test]
    public async Task Cors_Response_AllowsCredentials()
    {
        // Sin esto el browser no manda la cookie de sesion y toda llamada admin falla.
        using var request = Request(HttpMethod.Get, "/projects", AllowedOrigin);
        var response = await _client.SendAsync(request);

        response.Headers.GetValues("Access-Control-Allow-Credentials")
            .Should().ContainSingle().Which.Should().Be("true");
    }

    [Test]
    public async Task Cors_RegisterPreflight_AllowsBootstrapTokenHeader()
    {
        using var request = Request(HttpMethod.Options, "/admin/auth/register", AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-bootstrap-token");

        var response = await _client.SendAsync(request);

        response.Headers.GetValues("Access-Control-Allow-Headers")
            .Should().ContainSingle().Which.Should().Contain("X-Bootstrap-Token");
    }

    [Test]
    public async Task Cors_CreatedResponse_ExposesLocationHeader()
    {
        await RegisterAndLoginAsync(_client);

        using var request = Request(HttpMethod.Post, "/admin/projects", AllowedOrigin);
        request.Content = JsonContent.Create(new
        {
            title = "Cors",
            slug = $"cors-{Guid.NewGuid():N}",
            urlThumbnail = "https://example.com/img.png",
            description = "Descripcion",
            content = "Contenido"
        });

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Contains("Location").Should().BeTrue();
        response.Headers.GetValues("Access-Control-Expose-Headers")
            .Should().ContainSingle().Which.Should().Contain("Location");
    }

    [Test]
    public async Task Cors_WithoutAllowedOrigins_RegistersNoCrossOriginPolicy()
    {
        // Sin origins no hay politica: la API queda solo para same-origin. Lo que no
        // puede pasar es anunciar un origen que el browser despues rechaza por falta
        // de credenciales, que es como se rompia la sesion en silencio.
        await using var factory = new ApiWebApplicationFactory("Testing", ",");
        using var client = factory.CreateClient();

        using var crossOrigin = Request(HttpMethod.Get, "/projects", AllowedOrigin);
        var crossResponse = await client.SendAsync(crossOrigin);

        crossResponse.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();

        // Y el mismo origen sigue funcionando: es el caso del proxy same-origin.
        var sameOrigin = await client.GetAsync("/projects");
        sameOrigin.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
