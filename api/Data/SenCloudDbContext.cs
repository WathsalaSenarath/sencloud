using Microsoft.EntityFrameworkCore;
using SenCloud.Api.Models;

namespace SenCloud.Api.Data;

public class SenCloudDbContext(DbContextOptions<SenCloudDbContext> options) : DbContext(options)
{
    public DbSet<App> Apps => Set<App>();
    public DbSet<Deployment> Deployments => Set<Deployment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<App>(e =>
        {
            e.HasIndex(a => a.Name).IsUnique();          // no two apps with the same name/URL
            e.Property(a => a.Name).HasMaxLength(63);    // Kubernetes name limit
            e.Property(a => a.Image).HasMaxLength(255);
            e.Property(a => a.GitUrl).HasMaxLength(500);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20); // store "Running", not 2
        });

        modelBuilder.Entity<Deployment>(e =>
        {
            // No navigation property on App, so app JSON stays small and free of cycles
            e.HasOne<App>().WithMany().HasForeignKey(d => d.AppId).OnDelete(DeleteBehavior.Cascade);

            // Supports "latest deployments for an app" queries
            e.HasIndex(d => new { d.AppId, d.CreatedAt });

            e.Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(d => d.Image).HasMaxLength(255);
            e.Property(d => d.CommitSha).HasMaxLength(40);
            e.Property(d => d.Error).HasMaxLength(2000);
        });
    }
}