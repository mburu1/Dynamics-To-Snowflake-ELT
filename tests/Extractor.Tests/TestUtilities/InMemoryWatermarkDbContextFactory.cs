using Extractor.Data;
using Microsoft.EntityFrameworkCore;

namespace Extractor.Tests.TestUtilities;

internal static class InMemoryWatermarkDbContextFactory
{
    /// <summary>Creates a fresh, isolated in-memory <see cref="WatermarkDbContext"/> for a single test.</summary>
    public static WatermarkDbContext Create()
    {
        var options = new DbContextOptionsBuilder<WatermarkDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new WatermarkDbContext(options);
    }
}
