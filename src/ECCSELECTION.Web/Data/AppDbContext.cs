using ECCSELECTION.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace ECCSELECTION.Web.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<EccComponent> EccComponents => Set<EccComponent>();
    public DbSet<SyncLog> SyncLogs => Set<SyncLog>();
    public DbSet<ProjectPreset> ProjectPresets => Set<ProjectPreset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<EccComponent>(entity =>
        {
            entity.ToTable("EccComponents");
            entity.HasKey(e => e.Id);

            entity.HasIndex(e => e.Path).IsUnique();

            entity.Property(e => e.ComponentType)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(e => e.Name)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(e => e.Path)
                .HasMaxLength(500)
                .IsRequired();

            entity.Property(e => e.Sha)
                .HasMaxLength(64)
                .IsRequired();

            entity.Property(e => e.RawUrl).IsRequired();
            entity.Property(e => e.HtmlUrl).IsRequired();
            entity.Property(e => e.DescriptionEn).IsRequired();
            entity.Property(e => e.SummaryZh).IsRequired();
            entity.Property(e => e.SdlcRoles).IsRequired();
            entity.Property(e => e.TechStacks).IsRequired();
            entity.Property(e => e.ArchStyles).IsRequired();
            entity.Property(e => e.UsageGuide).IsRequired();
        });

        modelBuilder.Entity<SyncLog>(entity =>
        {
            entity.ToTable("SyncLogs");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
        });

        modelBuilder.Entity<ProjectPreset>(entity =>
        {
            entity.ToTable("ProjectPresets");
            entity.HasKey(e => e.Id);

            entity.HasIndex(e => e.Name);
            entity.HasIndex(e => e.UpdatedAtUtc);

            entity.Property(e => e.Name)
                .HasMaxLength(120)
                .IsRequired();

            entity.Property(e => e.Description)
                .HasMaxLength(500);

            entity.Property(e => e.ProjectType)
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(e => e.ProjectLifecycle)
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(e => e.ArchStyle)
                .HasMaxLength(32)
                .IsRequired();

            entity.Property(e => e.TechStacksJson).IsRequired();
            entity.Property(e => e.SdlcRolesJson).IsRequired();
            entity.Property(e => e.SelectedComponentPathsJson).IsRequired();
        });
    }
}
