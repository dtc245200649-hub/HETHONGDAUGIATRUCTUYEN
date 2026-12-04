using BidValidationService.Models;
using Microsoft.EntityFrameworkCore;

namespace BidValidationService.Data;

public class ValidationDbContext : DbContext
{
    public ValidationDbContext(DbContextOptions<ValidationDbContext> options) : base(options)
    {
    }

    public DbSet<AuctionSnapshot> Auctions => Set<AuctionSnapshot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AuctionSnapshot>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.StartingPrice).HasPrecision(18, 2);
            entity.Property(a => a.MinIncrement).HasPrecision(18, 2);
            entity.Property(a => a.CurrentPrice).HasPrecision(18, 2);
            entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(30);
        });
    }
}
