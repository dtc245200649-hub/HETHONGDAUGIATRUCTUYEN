using AuctionApi.Entities;
using Contracts.Models;
using Microsoft.EntityFrameworkCore;

namespace AuctionApi.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AuctionDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AuctionDbContext>>();

        for (var attempt = 1; attempt <= 10; attempt++)
        {
            try
            {
                await context.Database.EnsureCreatedAsync();

                if (context.Database.IsRelational())
                {
                    await context.Database.ExecuteSqlRawAsync("""
                        CREATE TABLE IF NOT EXISTS "IdempotencyRecords" (
                            "Id" uuid NOT NULL,
                            "AuctionId" uuid NOT NULL,
                            "IdempotencyKey" character varying(128) NOT NULL,
                            "BidId" uuid NOT NULL,
                            "Bidder" character varying(100) NOT NULL,
                            "Amount" numeric(18,2) NOT NULL,
                            "BidTime" timestamp with time zone NOT NULL,
                            "Status" character varying(50) NOT NULL,
                            "CreatedAt" timestamp with time zone NOT NULL,
                            CONSTRAINT "PK_IdempotencyRecords" PRIMARY KEY ("Id")
                        );
                        CREATE UNIQUE INDEX IF NOT EXISTS "IX_IdempotencyRecords_AuctionId_IdempotencyKey"
                        ON "IdempotencyRecords" ("AuctionId", "IdempotencyKey");
                        """);
                }
                break;
            }
            catch (Exception ex) when (attempt < 10)
            {
                logger.LogWarning(ex, "Database not ready (attempt {Attempt}/10). Retrying in 2s...", attempt);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }

        if (await context.Auctions.AnyAsync())
            return;

        var now = DateTime.UtcNow;

        var auctions = new List<Auction>
        {
            new()
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                ProductName = "MacBook Pro 16 M4 Max (36GB / 1TB)",
                Description = "Máy chính hãng mới 99%, fullbox, bảo hành 12 tháng. Phiên đấu giá mở trực tiếp.",
                ImageUrl = "https://images.unsplash.com/photo-1517336714731-489689fd1ca8?w=800",
                Seller = "alice_store",
                StartingPrice = 25000000m,
                ReservePrice = 30000000m,
                MinIncrement = 500000m,
                CurrentPrice = 25000000m,
                StartTime = now.AddMinutes(-30),
                EndTime = now.AddHours(6),
                Status = AuctionStatus.Open,
                CreatedAt = now.AddMinutes(-30),
                UpdatedAt = now.AddMinutes(-30)
            },
            new()
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                ProductName = "Sony Alpha A7 IV + FE 24-70mm GM II",
                Description = "Combo máy ảnh Mirrorless full-frame chuyên nghiệp, mới chụp 1.200 shot.",
                ImageUrl = "https://images.unsplash.com/photo-1516035069371-29a1b244cc32?w=800",
                Seller = "camera_hub",
                StartingPrice = 40000000m,
                ReservePrice = 45000000m,
                MinIncrement = 1000000m,
                CurrentPrice = 40000000m,
                StartTime = now.AddMinutes(-15),
                EndTime = now.AddHours(2),
                Status = AuctionStatus.Open,
                CreatedAt = now.AddMinutes(-15),
                UpdatedAt = now.AddMinutes(-15)
            },
            new()
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                ProductName = "Bàn phím cơ Custom Mode Sonnet",
                Description = "Bàn phím cơ custom anodized navy, brass weight, switch Oil King lubed.",
                ImageUrl = "https://images.unsplash.com/photo-1587829741301-dc798b83add3?w=800",
                Seller = "mech_vn",
                StartingPrice = 4500000m,
                ReservePrice = 5000000m,
                MinIncrement = 200000m,
                CurrentPrice = 4500000m,
                StartTime = now.AddMinutes(-10),
                EndTime = now.AddMinutes(45),
                Status = AuctionStatus.Open,
                CreatedAt = now.AddMinutes(-10),
                UpdatedAt = now.AddMinutes(-10)
            }
        };

        context.Auctions.AddRange(auctions);
        await context.SaveChangesAsync();
    }
}
