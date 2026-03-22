using HiandcoMvc.Models;
using Microsoft.EntityFrameworkCore;
using HiandcoMvc.Security;

namespace HiandcoMvc.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<SupplierOnboardingRecord> SupplierOnboardingRecords => Set<SupplierOnboardingRecord>();
    public DbSet<Product> Products => Set<Product>();


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasIndex(x => x.UserName).IsUnique();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.HasIndex(x => x.Role);
            entity.Property(x => x.UserName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(200).IsRequired();
            entity.Property(x => x.PasswordHash).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(30).IsRequired();
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.Property(x => x.EventType).HasMaxLength(120);
            entity.Property(x => x.IsSuccess).IsRequired();
            entity.Property(x => x.UserName).HasMaxLength(100);
            entity.Property(x => x.ActionName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ControllerName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Path).HasMaxLength(500).IsRequired();
            entity.Property(x => x.HttpMethod).HasMaxLength(10).IsRequired();
            entity.Property(x => x.Result).HasMaxLength(50).IsRequired();
            entity.Property(x => x.IpAddress).HasMaxLength(100);
            entity.Property(x => x.UserAgent).HasMaxLength(500);
            entity.Property(x => x.Message).HasMaxLength(1000);
            entity.HasIndex(x => x.PerformedAtUtc);
            entity.HasIndex(x => x.UserName);
            entity.HasIndex(x => x.EventType);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.HasIndex(x => x.Key).IsUnique();
            entity.Property(x => x.Key).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.CreatedAtUtc).IsRequired();
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.Property(x => x.Role).HasMaxLength(30).IsRequired();
            entity.HasIndex(x => x.Role);
            entity.HasIndex(x => new { x.Role, x.PermissionId }).IsUnique();

            entity
                .HasOne(x => x.Permission)
                .WithMany(x => x.RolePermissions)
                .HasForeignKey(x => x.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SupplierOnboardingRecord>(entity =>
        {
            entity.Property(x => x.BrandName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ContactEmail).HasMaxLength(200).IsRequired();
            entity.Property(x => x.ContactFirstName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ContactLastName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.LocalUserName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.ErrorMessage).HasMaxLength(2000);
            entity.Property(x => x.CreatedByUserName).HasMaxLength(100);

            entity.HasIndex(x => x.BrandName);
            entity.HasIndex(x => x.ContactEmail);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.Property(x => x.UrunAdi).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Aciklama).IsRequired();
            entity.Property(x => x.AnaKategoriAdi).HasMaxLength(200);
            entity.Property(x => x.KategoriIDleri).HasMaxLength(1000);
            entity.Property(x => x.Resimler).HasMaxLength(4000);
            entity.Property(x => x.UrunSayfaAdresi).HasMaxLength(500).IsRequired();
            entity.Property(x => x.VaryasyonlarJson);
            entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            entity.Property(x => x.ErrorMessage).HasMaxLength(2000);
            entity.Property(x => x.CreatedByUserName).HasMaxLength(100);

            entity.HasIndex(x => x.UrunAdi);
            entity.HasIndex(x => x.UrunSayfaAdresi).IsUnique();
            entity.HasIndex(x => x.TedarikciID);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.CreatedAtUtc);
        });
    }
}
