using Microsoft.EntityFrameworkCore;
using SegurAppApi.Entities;

namespace SegurAppApi.Data;

public class SegurAppDbContext : DbContext
{
    public SegurAppDbContext(DbContextOptions<SegurAppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();
    public DbSet<Keyword> Keywords => Set<Keyword>();
    public DbSet<AlertHistory> AlertHistories => Set<AlertHistory>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<SafeZone> SafeZones => Set<SafeZone>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Name).HasMaxLength(100).IsRequired();
            e.Property(u => u.Email).HasMaxLength(150).IsRequired();
            e.Property(u => u.Phone).HasMaxLength(20);
            e.Property(u => u.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<EmergencyContact>(e =>
        {
            e.HasOne(c => c.User)
             .WithMany(u => u.EmergencyContacts)
             .HasForeignKey(c => c.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.Property(c => c.Name).HasMaxLength(100).IsRequired();
            e.Property(c => c.Phone).HasMaxLength(20);
        });

        modelBuilder.Entity<Keyword>(e =>
        {
            e.HasOne(k => k.User)
             .WithMany(u => u.Keywords)
             .HasForeignKey(k => k.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(k => k.Contact)
             .WithMany()
             .HasForeignKey(k => k.ContactId)
             .OnDelete(DeleteBehavior.NoAction);
            e.Property(k => k.Word).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<AlertHistory>(e =>
        {
            e.HasOne(a => a.User)
             .WithMany(u => u.AlertHistories)
             .HasForeignKey(a => a.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(a => a.Keyword)
             .WithMany()
             .HasForeignKey(a => a.KeywordId)
             .OnDelete(DeleteBehavior.NoAction);
            e.Property(a => a.ClientAlertId).HasMaxLength(64);
            e.HasIndex(a => new { a.UserId, a.ClientAlertId });
        });

        modelBuilder.Entity<DeviceToken>(e =>
        {
            e.HasOne(d => d.User)
             .WithMany(u => u.DeviceTokens)
             .HasForeignKey(d => d.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.Property(d => d.Token).IsRequired();
            e.Property(d => d.Platform).HasMaxLength(20);
        });

        modelBuilder.Entity<PasswordResetToken>(e =>
        {
            e.HasOne(p => p.User)
             .WithMany(u => u.PasswordResetTokens)
             .HasForeignKey(p => p.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.Property(p => p.Token).HasMaxLength(64).IsRequired();
            e.HasIndex(p => p.Token);
        });

        modelBuilder.Entity<SafeZone>(e =>
        {
            e.HasOne(s => s.User)
             .WithMany(u => u.SafeZones)
             .HasForeignKey(s => s.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.Property(s => s.Name).HasMaxLength(100).IsRequired();
            e.Property(s => s.Address).HasMaxLength(250).IsRequired();
            e.Property(s => s.StreetNumber).HasMaxLength(20);
            e.Property(s => s.City).HasMaxLength(100);
            e.Property(s => s.State).HasMaxLength(100);
            e.Property(s => s.AdditionalReference).HasMaxLength(250);
            e.HasIndex(s => s.UserId);
        });
    }
}
