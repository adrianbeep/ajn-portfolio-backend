using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Infrastructure.Persistence;
using System.Net.Http;

namespace Api.Tests;

public class ApiWebApplicationFactory : WebApplicationFactory<Program>, IAsyncDisposable
{
    private readonly string _dbPath = $"test-{Guid.NewGuid():N}.db";
    private readonly string _environmentName;

    public ApiWebApplicationFactory(string environmentName = "Testing", string corsOrigins = "http://localhost:3000")
    {
        _environmentName = environmentName;
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", environmentName);
        Environment.SetEnvironmentVariable("TESTING_CONNECTION_STRING", $"DataSource={_dbPath}");
        Environment.SetEnvironmentVariable("ASPNETCORE_BOOTSTRAP__TOKEN", "bootstrap-token-123");
        // "," se parte en dos vacios y RemoveEmptyEntries los saca: el resultado es una
        // lista de origins vacia, que es el caso que hay que poder probar.
        Environment.SetEnvironmentVariable("ASPNETCORE_CORS__ALLOWEDORIGINS", corsOrigins);
        // appsettings.json (el que se carga fuera de Development y Testing) no tiene
        // seccion Jwt, asi que estos valores por variable de entorno hacen que la app
        // levante en cualquier environment. Son los mismos de appsettings.Testing.json.
        Environment.SetEnvironmentVariable("ASPNETCORE_Jwt__Issuer", "AJNPortfolio");
        Environment.SetEnvironmentVariable("ASPNETCORE_Jwt__Audience", "AJNPortfolioAdmin");
        Environment.SetEnvironmentVariable("ASPNETCORE_Jwt__Secret", "EstaEsUnaClaveSuperSecretaDeAlMenos32CaracteresParaQueElJWTNoExplote!");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environmentName);

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(s => s.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor != null) services.Remove(descriptor);

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite($"DataSource={_dbPath}"));

            var provider = services.BuildServiceProvider();
            using var scope = provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
        });
    }

    public new async ValueTask DisposeAsync()
    {
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { }
        }
        await base.DisposeAsync();
    }
}