using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MockDynamicsApi.Data;

namespace MockDynamicsApi.Tests.Integration;

/// <summary>
/// Boots the real ASP.NET Core pipeline (routing, model validation, the global exception
/// handler, JSON serialization) in-process. Runs under the "Testing" environment, which
/// Program.cs uses as a signal to skip its own SqlServer registration entirely - this
/// factory's in-memory <see cref="AppDbContext"/> registration is the only provider ever
/// configured, so there's no possibility of two EF Core providers colliding.
/// </summary>
public class ApiWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"IntegrationTests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }
}
