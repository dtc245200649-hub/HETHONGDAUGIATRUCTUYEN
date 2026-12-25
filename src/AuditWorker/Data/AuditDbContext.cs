using AuditWorker.Entities;
using Microsoft.EntityFrameworkCore;

namespace AuditWorker.Data;

public class AuditDbContext : DbContext
{
    public AuditDbContext(DbContextOptions<AuditDbContext> options) : base(options)
    {
    }

    public DbSet<BidHistoryRecord> BidHistories => Set<BidHistoryRecord>();
    public DbSet<AuditLogRecord> AuditLogs => Set<AuditLogRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<BidHistoryRecord>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.Property(b => b.Amount).HasPrecision(18, 2);
            entity.HasIndex(b => new { b.AuctionId, b.BidTime });
        });

        modelBuilder.Entity<AuditLogRecord>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => new { l.AuctionId, l.OccurredAt });
        });
    }
}
