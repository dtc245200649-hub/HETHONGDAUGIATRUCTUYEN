using AuctionApi.Data;
using AuctionApi.Entities;
using Contracts.Events;
using Contracts.Models;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace AuctionApi.Services;

public interface IAuctionClosingService
{
    Task<Auction?> CloseAuctionAsync(Guid auctionId, bool allowEarlyClose, CancellationToken cancellationToken = default);
    Task<int> CloseExpiredAuctionsAsync(CancellationToken cancellationToken = default);
}

public class AuctionClosingService : IAuctionClosingService
{
    private readonly AuctionDbContext _context;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<AuctionClosingService> _logger;

    public AuctionClosingService(
        AuctionDbContext context,
        IPublishEndpoint publishEndpoint,
        ILogger<AuctionClosingService> logger)
    {
        _context = context;
        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task<Auction?> CloseAuctionAsync(
        Guid auctionId,
        bool allowEarlyClose,
        CancellationToken cancellationToken = default)
    {
        var auction = await _context.Auctions.FirstOrDefaultAsync(a => a.Id == auctionId, cancellationToken);
        if (auction is null)
        {
            return null;
        }

        if (auction.Status is AuctionStatus.Finished or AuctionStatus.ReserveNotMet or AuctionStatus.NoBids)
        {
            return auction;
        }

        var now = DateTime.UtcNow;
        if (!allowEarlyClose && auction.EndTime > now)
        {
            return auction;
        }

        await FinalizeAuctionAsync(auction, now, cancellationToken);
        return auction;
    }

    public async Task<int> CloseExpiredAuctionsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expiredAuctions = await _context.Auctions
            .Where(a => (a.Status == AuctionStatus.Open || a.Status == AuctionStatus.Scheduled) && a.EndTime <= now)
            .ToListAsync(cancellationToken);

        if (expiredAuctions.Count == 0)
        {
            return 0;
        }

        foreach (var auction in expiredAuctions)
        {
            await FinalizeAuctionAsync(auction, now, cancellationToken);
        }

        return expiredAuctions.Count;
    }

    private async Task FinalizeAuctionAsync(Auction auction, DateTime endedAt, CancellationToken cancellationToken)
    {
        var highestBid = await _context.BidHistories
            .Where(b => b.AuctionId == auction.Id && b.Status == "Accepted")
            .OrderByDescending(b => b.Amount)
            .ThenBy(b => b.BidTime)
            .FirstOrDefaultAsync(cancellationToken);

        var hasBids = highestBid is not null || (auction.BidCount > 0 && !string.IsNullOrWhiteSpace(auction.CurrentHighestBidder));
        var bestBidder = highestBid?.Bidder ?? auction.CurrentHighestBidder;
        var bestAmount = highestBid?.Amount ?? auction.CurrentPrice;

        if (!hasBids)
        {
            auction.Status = AuctionStatus.NoBids;
            auction.Winner = null;
            auction.WinningAmount = null;
        }
        else if (bestAmount >= auction.ReservePrice)
        {
            auction.Status = AuctionStatus.Finished;
            auction.Winner = bestBidder;
            auction.WinningAmount = bestAmount;
        }
        else
        {
            auction.Status = AuctionStatus.ReserveNotMet;
            auction.Winner = null;
            auction.WinningAmount = bestAmount;
        }

        auction.UpdatedAt = endedAt;
        auction.Version += 1;

        await _context.SaveChangesAsync(cancellationToken);

        var endedEvent = new AuctionEnded
        {
            AuctionId = auction.Id,
            ProductName = auction.ProductName,
            Seller = auction.Seller,
            Winner = auction.Winner,
            WinningAmount = auction.WinningAmount,
            ItemSold = auction.Status == AuctionStatus.Finished,
            FinalStatus = auction.Status.ToString(),
            EndedAt = endedAt
        };

        await _publishEndpoint.Publish(endedEvent, cancellationToken);

        _logger.LogInformation(
            "Closed auction {AuctionId} with status {Status}. Winner={Winner}, Amount={Amount}",
            auction.Id, auction.Status, auction.Winner ?? "None", auction.WinningAmount);
    }
}

public class AuctionClosingBackgroundService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AuctionClosingBackgroundService> _logger;

    public AuctionClosingBackgroundService(
        IServiceProvider serviceProvider,
        ILogger<AuctionClosingBackgroundService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var closingService = scope.ServiceProvider.GetRequiredService<IAuctionClosingService>();
                var closedCount = await closingService.CloseExpiredAuctionsAsync(stoppingToken);
                if (closedCount > 0)
                {
                    _logger.LogInformation("Automatically closed {Count} expired auctions.", closedCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while closing expired auctions.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
