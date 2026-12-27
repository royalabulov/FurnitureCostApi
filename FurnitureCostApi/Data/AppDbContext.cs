using System.Text.Json;
using FurnitureCostApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FurnitureCostApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Material> Materials => Set<Material>();

    public DbSet<ProductionPlan> Plans => Set<ProductionPlan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Material>(material =>
        {
            material.Property(m => m.Name).HasMaxLength(100);
            material.Property(m => m.Type).HasConversion<string>().HasMaxLength(20);
        });

        modelBuilder.Entity<ProductionPlan>(plan =>
        {
            plan.Property(p => p.Name).HasMaxLength(100);
            plan.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);

            // Both are written once and always read as a whole, so they are stored as documents.
            StoreAsJson(plan.Property(p => p.Input));
            StoreAsJson(plan.Property(p => p.Result));

            // Only the plans that workers look for. Finished plans do not make the index larger.
            plan.HasIndex(p => p.Id, "IX_Plans_Unfinished").HasFilter("\"Status\" IN ('Queued', 'Running')");
        });
    }

    private static void StoreAsJson<T>(PropertyBuilder<T> property)
        => property.HasColumnType("jsonb").HasConversion(
            value => JsonSerializer.Serialize(value, JsonSerializerOptions.Default),
            json => JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Default)!);
}
