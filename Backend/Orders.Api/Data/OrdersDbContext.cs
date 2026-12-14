using Microsoft.EntityFrameworkCore;
using Orders.Api.Models;

namespace Orders.Api.Data;

public class OrdersDbContext : DbContext
{
    public OrdersDbContext(DbContextOptions<OrdersDbContext> options) : base(options) { }

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Provider> Providers => Set<Provider>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderNote> OrderNotes => Set<OrderNote>();
    public DbSet<StatusChange> StatusHistory => Set<StatusChange>();
    public DbSet<OrderDocument> OrderDocuments => Set<OrderDocument>();
    public DbSet<Issue> Issues => Set<Issue>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Patient>(e =>
        {
            e.ToTable("patients");
            e.Property(p => p.Gender).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.LastName).HasMaxLength(100).IsRequired();
            e.Property(p => p.FirstName).HasMaxLength(100).IsRequired();
            e.HasIndex(p => new { p.LastName, p.FirstName });
        });

        b.Entity<Provider>(e =>
        {
            e.ToTable("providers");
            e.Property(p => p.HospitalCode).HasMaxLength(50).IsRequired();
            e.HasIndex(p => p.HospitalCode);
        });

        b.Entity<Order>(e =>
        {
            e.ToTable("orders");
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.OrderType).HasConversion<string>().HasMaxLength(20);

            e.HasOne(o => o.Patient).WithMany().HasForeignKey(o => o.PatientId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(o => o.Provider).WithMany().HasForeignKey(o => o.ProviderId)
                .OnDelete(DeleteBehavior.Restrict);

            // 1:1 children share the order's id as their key
            e.HasOne(o => o.Payment).WithOne().HasForeignKey<OrderPayment>(x => x.OrderId);
            e.HasOne(o => o.Test).WithOne().HasForeignKey<OrderTest>(x => x.OrderId);
            e.HasOne(o => o.Consent).WithOne().HasForeignKey<OrderConsent>(x => x.OrderId);

            // 1:many children
            e.HasMany(o => o.Notes).WithOne().HasForeignKey(x => x.OrderId);
            e.HasMany(o => o.StatusHistory).WithOne().HasForeignKey(x => x.OrderId);
            e.HasMany(o => o.Issues).WithOne().HasForeignKey(x => x.OrderId);
            e.HasMany(o => o.Documents).WithOne().HasForeignKey(x => x.OrderId);

            e.HasIndex(o => o.AccessionNumber).IsUnique();   // many NULLs allowed in Postgres
            e.HasIndex(o => new { o.Status, o.OrderType, o.OrderedDate });
            e.HasIndex(o => o.MedicalRefNumber);

            e.Property(o => o.Version).IsConcurrencyToken();
            e.HasQueryFilter(o => !o.IsDeleted);

            e.Property(o => o.ExternalOrderId).HasMaxLength(100);
            e.Property(o => o.SourceSystem).HasMaxLength(100);
            // Same external id can't be submitted twice by the same system
            e.HasIndex(o => new { o.SourceSystem, o.ExternalOrderId }).IsUnique();
        });

        b.Entity<OrderPayment>(e =>
        {
            e.ToTable("order_payments");
            e.HasKey(x => x.OrderId);
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(20);
        });

        b.Entity<OrderTest>(e =>
        {
            e.ToTable("order_tests");
            e.HasKey(x => x.OrderId);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(20);
            e.HasMany(x => x.Tests).WithOne().HasForeignKey(x => x.OrderId);
            e.HasMany(x => x.Icd10Codes).WithOne().HasForeignKey(x => x.OrderId);
        });

        b.Entity<OrderTestName>().ToTable("order_test_names");
        b.Entity<OrderIcd10>().ToTable("order_icd10_codes");

        b.Entity<OrderConsent>(e =>
        {
            e.ToTable("order_consents");
            e.HasKey(x => x.OrderId);
        });

        b.Entity<OrderNote>().ToTable("order_notes");
        b.Entity<StatusChange>(e =>
        {
            e.ToTable("order_status_history");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        });
        b.Entity<Issue>().ToTable("order_issues");
        b.Entity<OrderDocument>().ToTable("order_documents");
    }
}