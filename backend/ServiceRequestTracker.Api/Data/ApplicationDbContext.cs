using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ServiceRequestTracker.Api.Models;

namespace ServiceRequestTracker.Api.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<RequestCategory> RequestCategories => Set<RequestCategory>();
    public DbSet<TicketSequence> TicketSequences => Set<TicketSequence>();
    public DbSet<RequestComment> RequestComments => Set<RequestComment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TicketSequence>(entity =>
        {
            entity.ToTable("ticket_sequences");

            entity.HasKey(e => e.Year);

            entity.Property(e => e.Year)
                .ValueGeneratedNever();

            entity.Property(e => e.LastNumber)
                .IsRequired();
        });

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName)
                .IsRequired()
                .HasMaxLength(100);
        });

        // Ensure timestamps read back from MySQL or SQLite retain DateTimeKind.Utc so JSON includes 'Z'.
        var utcDateTimeConverter = new ValueConverter<DateTime, DateTime>(
            v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

        modelBuilder.Entity<RequestCategory>(entity =>
        {
            entity.ToTable("request_categories");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.Description)
                .HasMaxLength(500);

            entity.Property(e => e.IsActive)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(e => e.CreatedAt)
                .IsRequired()
                .HasConversion(utcDateTimeConverter);

            entity.Property(e => e.UpdatedAt)
                .IsRequired()
                .HasConversion(utcDateTimeConverter);

            entity.HasIndex(e => e.Name)
                .IsUnique();

            entity.HasIndex(e => e.IsActive);
        });

        modelBuilder.Entity<ServiceRequest>(entity =>
        {
            entity.ToTable("service_requests");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.TicketNumber)
                .IsRequired()
                .HasMaxLength(30);

            entity.HasIndex(e => e.TicketNumber)
                .IsUnique();

            entity.Property(e => e.Title)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(e => e.Priority)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(e => e.Status)
                .IsRequired()
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(e => e.CreatedAt)
                .IsRequired()
                .HasConversion(utcDateTimeConverter);

            entity.Property(e => e.UpdatedAt)
                .IsRequired()
                .HasConversion(utcDateTimeConverter);

            entity.Property(e => e.CreatedByUserId)
                .HasMaxLength(255);

            entity.HasOne(e => e.CreatedByUser)
                .WithMany()
                .HasForeignKey(e => e.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(e => e.CategoryId)
                .IsRequired();

            entity.HasOne(e => e.Category)
                .WithMany(c => c.ServiceRequests)
                .HasForeignKey(e => e.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.Status);
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.CreatedByUserId);
            entity.HasIndex(e => e.CategoryId);
        });

        modelBuilder.Entity<RequestComment>(entity =>
        {
            entity.ToTable("request_comments");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .ValueGeneratedOnAdd();

            entity.Property(e => e.ServiceRequestId)
                .IsRequired();

            entity.HasOne(e => e.ServiceRequest)
                .WithMany(r => r.Comments)
                .HasForeignKey(e => e.ServiceRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(e => e.UserId)
                .IsRequired()
                .HasMaxLength(255);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(e => e.Content)
                .IsRequired()
                .HasMaxLength(2000);

            entity.Property(e => e.CreatedAt)
                .IsRequired()
                .HasConversion(utcDateTimeConverter);

            entity.HasIndex(e => new { e.ServiceRequestId, e.CreatedAt, e.Id });
            entity.HasIndex(e => e.UserId);
        });
    }
}
