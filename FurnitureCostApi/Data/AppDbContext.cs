using FurnitureCostApi.Models;
using Microsoft.EntityFrameworkCore;

namespace FurnitureCostApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Material> Materials => Set<Material>();

    public DbSet<Quote> Quotes => Set<Quote>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Material>(material =>
        {
            material.Property(m => m.Name).HasMaxLength(100);
            material.Property(m => m.Type).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<Quote>(quote =>
        {
            quote.Property(q => q.ProductName).HasMaxLength(100);
            quote.Property(q => q.CreatedAtUtc).HasConversion(
                value => value,
                value => DateTime.SpecifyKind(value, DateTimeKind.Utc)); // SQLite does not store the kind
            quote.HasMany(q => q.Lines).WithOne().IsRequired().OnDelete(DeleteBehavior.Cascade);
        });
    }
}
