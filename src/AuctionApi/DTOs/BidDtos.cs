using System.ComponentModel.DataAnnotations;
using AuctionApi.Entities;

namespace AuctionApi.DTOs;

public record PlaceBidRequest
{
    [Required]
    [MaxLength(100)]
    public string Bidder { get; init; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "Bid amount must be greater than 0.")]
    public decimal Amount { get; init; }
}

public record BidResponse(
    Guid Id,
    Guid AuctionId,
    string Bidder,
    decimal Amount,
    DateTime BidTime,
    string Status)
{
    public static BidResponse FromEntity(BidHistory bid) => new(
        bid.Id,
        bid.AuctionId,
        bid.Bidder,
        bid.Amount,
        bid.BidTime,
        bid.Status);
}
