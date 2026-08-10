using Microsoft.EntityFrameworkCore;
using MockDynamicsApi.Data;

namespace MockDynamicsApi.Tests.TestUtilities;

internal static class InMemoryDbContextFactory
{
    /// <summary>Creates a fresh, isolated in-memory <see cref="AppDbContext"/> for a single test.</summary>
    public static AppDbContext Create()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }
}
