using FluentAssertions;
using NUnit.Framework;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Api.Tests;

// El slug es la clave del dominio y el indice unico de la base lo cubre. Sin
// un chequeo previo, un slug repetido llega al insert y revienta como un 500 de
// servidor, cuando es un error del cliente.
[TestFixture]
public class SlugUniquenessTests
{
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

    private async Task AuthenticateAsync()
    {
        var email = $"slug{Guid.NewGuid():N}@test.com";

        using var register = new HttpRequestMessage(HttpMethod.Post, "/admin/auth/register");
        register.Content = JsonContent.Create(new { Email = email, Password = Password });
        register.Headers.Add("X-Bootstrap-Token", BootstrapToken);
        (await _client.SendAsync(register)).StatusCode.Should().Be(HttpStatusCode.OK);

        var login = await _client.PostAsJsonAsync("/admin/auth/login", new { Email = email, Password = Password });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<HttpResponseMessage> CreateProjectAsync(string slug)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/projects");
        request.Content = JsonContent.Create(new
        {
            title = "Proyecto",
            slug,
            urlThumbnail = "https://example.com/thumb.png",
            description = "Descripcion",
            content = "# Contenido"
        });

        return await _client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> CreateContributionAsync(string slug)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/admin/contributions");
        request.Content = JsonContent.Create(new
        {
            title = "Contribution",
            slug,
            urlThumbnail = "https://example.com/thumb.png",
            urlPrContribution = "https://github.com/owner/repo/pull/1",
            description = "Descripcion",
            content = "# Contenido"
        });

        return await _client.SendAsync(request);
    }

    private static async Task<string> ReadTitleAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("title").GetString()!;
    }

    [Test]
    public async Task Project_WithAnExistingSlug_Returns409()
    {
        await AuthenticateAsync();
        var slug = $"dup-{Guid.NewGuid():N}";

        (await CreateProjectAsync(slug)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await CreateProjectAsync(slug);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadTitleAsync(response)).Should().Be("Project.SlugAlreadyExists");
    }

    [Test]
    public async Task Contribution_WithAnExistingSlug_Returns409()
    {
        await AuthenticateAsync();
        var slug = $"dup-{Guid.NewGuid():N}";

        (await CreateContributionAsync(slug)).StatusCode.Should().Be(HttpStatusCode.Created);

        var response = await CreateContributionAsync(slug);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadTitleAsync(response)).Should().Be("Contribution.SlugAlreadyExists");
    }

    [Test]
    public async Task AProjectAndAContribution_CanShareTheSameSlug()
    {
        // Los indices unicos son por tabla: los slugs de projects y de
        // contributions viven en espacios separados.
        await AuthenticateAsync();
        var slug = $"shared-{Guid.NewGuid():N}";

        (await CreateProjectAsync(slug)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await CreateContributionAsync(slug)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Test]
    public async Task Project_WithTheSlugOfASoftDeletedProject_Returns409()
    {
        // El indice unico de la base cubre las filas soft-deleted: el slug de un
        // project borrado sigue ocupado.
        await AuthenticateAsync();
        var slug = $"deleted-{Guid.NewGuid():N}";

        (await CreateProjectAsync(slug)).StatusCode.Should().Be(HttpStatusCode.Created);

        using var delete = new HttpRequestMessage(HttpMethod.Delete, $"/admin/projects/{slug}");
        (await _client.SendAsync(delete)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var response = await CreateProjectAsync(slug);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadTitleAsync(response)).Should().Be("Project.SlugAlreadyExists");
    }
}
