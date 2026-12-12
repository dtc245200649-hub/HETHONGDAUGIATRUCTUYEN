namespace Contracts.Events;

public record BidAccepted
{
    public Guid BidId { get; init; }
    public Guid AuctionId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string Bidder { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public decimal PreviousPrice { get; init; }
    public int BidCount { get; init; }
    public DateTime BidTime { get; init; }
}
