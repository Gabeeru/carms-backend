using CARMS.Core.Entities;
using CARMS.Core.Entities.MasterData;
using CARMS.Core.Enums;
using CARMS.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CARMS.Infrastructure.Data;

public class CARMSDbContext(DbContextOptions<CARMSDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    // ---- Master data (admin-managed, full CRUD) ----
    public DbSet<Barangay> Barangays => Set<Barangay>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<ResidenceLgu> ResidenceLgus => Set<ResidenceLgu>();
    public DbSet<AgeBracket> AgeBrackets => Set<AgeBracket>();
    public DbSet<Disposition> Dispositions => Set<Disposition>();
    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();
    public DbSet<ApprehendingUnit> ApprehendingUnits => Set<ApprehendingUnit>();

    // ---- Operations ----
    public DbSet<Child> Children => Set<Child>();
    public DbSet<Apprehension> Apprehensions => Set<Apprehension>();
    public DbSet<ApprehensionChild> ApprehensionChildren => Set<ApprehensionChild>();
    public DbSet<CarCase> CarCases => Set<CarCase>();
    public DbSet<CarCaseNote> CarCaseNotes => Set<CarCaseNote>();
    public DbSet<CaseService> CaseServices => Set<CaseService>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Master data labels are unique
        modelBuilder.Entity<Barangay>().HasIndex(b => b.Name).IsUnique();
        modelBuilder.Entity<ResidenceLgu>().HasIndex(l => l.Name).IsUnique();
        modelBuilder.Entity<AgeBracket>().HasIndex(a => a.Label).IsUnique();
        modelBuilder.Entity<AgeBracket>().HasIndex(a => a.SortOrder).IsUnique();
        modelBuilder.Entity<Disposition>().HasIndex(d => d.Label).IsUnique();
        modelBuilder.Entity<ServiceType>().HasIndex(s => s.Label).IsUnique();
        modelBuilder.Entity<ApprehendingUnit>().HasIndex(u => u.Label).IsUnique();

        // A child can only appear once per apprehension
        modelBuilder.Entity<ApprehensionChild>()
            .HasIndex(ac => new { ac.ApprehensionId, ac.ChildId })
            .IsUnique();

        // Store enum as readable text
        modelBuilder.Entity<CarCase>()
            .Property(c => c.Status)
            .HasConversion<string>()
            .HasMaxLength(20);

        // Local wall-clock times (Philippines) and dates — no timezone conversion
        modelBuilder.Entity<Apprehension>().Property(a => a.OccurredAt).HasColumnType("timestamp without time zone");
        modelBuilder.Entity<CarCase>().Property(c => c.OpenedAt).HasColumnType("timestamp without time zone");
        modelBuilder.Entity<CarCase>().Property(c => c.ClosedAt).HasColumnType("timestamp without time zone");
        modelBuilder.Entity<Child>().Property(c => c.BirthDate).HasColumnType("date");
        modelBuilder.Entity<CaseService>().Property(s => s.RenderedOn).HasColumnType("date");
    }
}
