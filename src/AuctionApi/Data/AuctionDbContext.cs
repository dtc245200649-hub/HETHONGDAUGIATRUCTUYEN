using AuctionApi.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuctionApi.Data;

public class AuctionDbContext : DbContext
{
    public AuctionDbContext(DbContextOptions<AuctionDbContext> options) : base(options)
    {
    }

    public DbSet<Auction> Auctions => Set<Auction>();
    public DbSet<BidHistory> BidHistories => Set<BidHistory>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Auction>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.StartingPrice).HasPrecision(18, 2);
            entity.Property(a => a.ReservePrice).HasPrecision(18, 2);
            entity.Property(a => a.MinIncrement).HasPrecision(18, 2);
            entity.Property(a => a.CurrentPrice).HasPrecision(18, 2);
            entity.Property(a => a.WinningAmount).HasPrecision(18, 2);
            entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(a => a.Version).IsConcurrencyToken();
            entity.HasIndex(a => a.Status);
            entity.HasIndex(a => a.EndTime);
        });

        modelBuilder.Entity<BidHistory>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Amount).HasPrecision(18, 2);
            entity.HasIndex(b => new { b.AuctionId, b.BidTime });
            entity.HasOne(b => b.Auction)
                .WithMany(a => a.Bids)
                .HasForeignKey(b => b.AuctionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => new { l.AuctionId, l.OccurredAt });
        });

        modelBuilder.Entity<IdempotencyRecord>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.Amount).HasPrecision(18, 2);
            entity.HasIndex(r => new { r.AuctionId, r.IdempotencyKey }).IsUnique();
        });
    }
}
