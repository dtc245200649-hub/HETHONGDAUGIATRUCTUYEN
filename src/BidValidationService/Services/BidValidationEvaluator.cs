using BidValidationService.Models;
using Contracts.Models;

namespace BidValidationService.Services;

public record ValidationOutcome(
    bool IsValid,
    string ErrorCode,
    string Message,
    decimal MinimumRequiredAmount);

public static class BidValidationEvaluator
{
    public static ValidationOutcome Evaluate(
        AuctionSnapshot? auction,
        string bidder,
        decimal amount,
        DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(bidder))
        {
            return new ValidationOutcome(false, "INVALID_BIDDER", "Bidder name is required.", 0m);
        }

        if (amount <= 0)
        {
            return new ValidationOutcome(false, "INVALID_AMOUNT", "Bid amount must be greater than 0.", 0m);
        }

        if (auction is null)
        {
            return new ValidationOutcome(false, "AUCTION_NOT_FOUND", "Auction does not exist.", 0m);
        }

        if (auction.Status != AuctionStatus.Open)
        {
            return new ValidationOutcome(false, "AUCTION_NOT_OPEN",
                $"Auction status is '{auction.Status}' and cannot accept bids.", 0m);
        }

        if (utcNow < auction.StartTime)
        {
            return new ValidationOutcome(false, "AUCTION_NOT_STARTED",
                "Auction has not started yet.", 0m);
        }

        if (utcNow >= auction.EndTime)
        {
            return new ValidationOutcome(false, "AUCTION_ENDED",
                "Auction has already ended.", 0m);
        }

        if (string.Equals(auction.Seller, bidder.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return new ValidationOutcome(false, "SELF_BID_NOT_ALLOWED",
                "Seller cannot bid on their own auction.", 0m);
        }

        var minimumRequired = auction.BidCount == 0
            ? auction.StartingPrice
            : auction.CurrentPrice + auction.MinIncrement;

        if (amount < minimumRequired)
        {
            return new ValidationOutcome(false, "BID_TOO_LOW",
                $"Bid amount {amount:N0} is below minimum required {minimumRequired:N0}.",
                minimumRequired);
        }

        return new ValidationOutcome(true, string.Empty, "Bid is valid.", minimumRequired);
    }
}
