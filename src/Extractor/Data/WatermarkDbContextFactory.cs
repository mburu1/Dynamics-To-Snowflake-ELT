using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Extractor.Data;

/// <summary>
/// Lets `dotnet ef` tooling construct <see cref="WatermarkDbContext"/> at design time, since
/// this console app has no static host-builder entry point for the tooling to discover.
/// </summary>
public class WatermarkDbContextFactory : IDesignTimeDbContextFactory<WatermarkDbContext>
{
    public WatermarkDbContext CreateDbContext(string[] args)
    {
        var environmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Development";

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environmentName}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration["WatermarkDb:ConnectionString"];

        var optionsBuilder = new DbContextOptionsBuilder<WatermarkDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        return new WatermarkDbContext(optionsBuilder.Options);
    }
}
