using AuctionApi.Data;
using Contracts.Models;
using Microsoft.EntityFrameworkCore;

namespace AuctionApi.Services;

public class LocalBidValidationClient : IBidValidationClient
{
    private readonly AuctionDbContext _context;

    public LocalBidValidationClient(AuctionDbContext context)
    {
        _context = context;
    }

    public async Task<BidValidationResult> ValidateBidAsync(
        Guid auctionId,
        string bidder,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        var auction = await _context.Auctions.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == auctionId, cancellationToken);

        if (auction is null)
        {
            return new BidValidationResult(false, "AUCTION_NOT_FOUND", $"Auction {auctionId} not found.", 0m);
        }

        var now = DateTime.UtcNow;
        if (auction.Status != AuctionStatus.Open || now < auction.StartTime || now >= auction.EndTime)
        {
            return new BidValidationResult(false, "AUCTION_NOT_OPEN", "Auction is not currently open for bidding.", 0m);
        }

        if (string.Equals(auction.Seller, bidder, StringComparison.OrdinalIgnoreCase))
        {
            return new BidValidationResult(false, "SELF_BID_NOT_ALLOWED", "Seller cannot bid on their own auction.", 0m);
        }

        var minRequired = auction.BidCount == 0
            ? auction.StartingPrice
            : auction.CurrentPrice + auction.MinIncrement;

        if (amount < minRequired)
        {
            return new BidValidationResult(false, "BID_TOO_LOW",
                $"Bid amount must be at least {minRequired:N0}.", minRequired);
        }

        return new BidValidationResult(true, string.Empty, "Bid is valid.", minRequired);
    }
}
