using Extractor.Models;
using Microsoft.EntityFrameworkCore;

namespace Extractor.Data;

public class WatermarkDbContext : DbContext
{
    public WatermarkDbContext(DbContextOptions<WatermarkDbContext> options) : base(options)
    {
    }

    public DbSet<WatermarkRecord> Watermarks => Set<WatermarkRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WatermarkRecord>(entity =>
        {
            entity.ToTable("Watermarks");
            entity.HasKey(w => w.EntityName);
            entity.Property(w => w.EntityName).HasMaxLength(100);
        });

        base.OnModelCreating(modelBuilder);
    }
}
