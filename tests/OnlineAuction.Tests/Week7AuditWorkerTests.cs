using AuditWorker.Consumers;
using AuditWorker.Data;
using Contracts.Events;
using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OnlineAuction.Tests;

public class Week7AuditWorkerTests
{
    [Fact]
    public async Task AuditWorker_ShouldPersistBidHistoryAndAuditLogs_OnBidAcceptedAndAuctionEnded()
    {
        var dbName = $"AuditWorkerTestDb_{Guid.NewGuid():N}";

        await using var provider = new ServiceCollection()
            .AddLogging()
            .AddDbContext<AuditDbContext>(options => options.UseInMemoryDatabase(dbName))
            .AddMassTransitTestHarness(cfg =>
            {
                cfg.AddConsumer<BidAcceptedAuditConsumer>();
                cfg.AddConsumer<AuctionEndedAuditConsumer>();
            })
            .BuildServiceProvider(true);

        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        var auctionId = Guid.NewGuid();
        var bidId = Guid.NewGuid();

        await harness.Bus.Publish(new BidAccepted
        {
            BidId = bidId,
            AuctionId = auctionId,
            ProductName = "Leica Q3",
            Bidder = "bidder_tuan",
            Amount = 120000000m,
            PreviousPrice = 115000000m,
            BidCount = 3,
            BidTime = DateTime.UtcNow
        });

        await harness.Bus.Publish(new AuctionEnded
        {
            AuctionId = auctionId,
            ProductName = "Leica Q3",
            Seller = "camera_store",
            Winner = "bidder_tuan",
            WinningAmount = 120000000m,
            ItemSold = true,
            FinalStatus = "Finished",
            EndedAt = DateTime.UtcNow
        });

        Assert.True(await harness.Consumed.Any<BidAccepted>(x => x.Context.Message.BidId == bidId));
        Assert.True(await harness.Consumed.Any<AuctionEnded>(x => x.Context.Message.AuctionId == auctionId));

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AuditDbContext>();

        var bidRecord = await db.BidHistories.FirstOrDefaultAsync(b => b.Id == bidId);
        Assert.NotNull(bidRecord);
        Assert.Equal("bidder_tuan", bidRecord!.Bidder);
        Assert.Equal(120000000m, bidRecord.Amount);

        var auditLogs = await db.AuditLogs
            .Where(l => l.AuctionId == auctionId)
            .ToListAsync();

        Assert.Contains(auditLogs, l => l.EventType == "BidAccepted" && l.Actor == "bidder_tuan");
        Assert.Contains(auditLogs, l => l.EventType == "AuctionEnded" && l.Actor == "bidder_tuan");

        await harness.Stop();
    }
}
