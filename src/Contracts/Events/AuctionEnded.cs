namespace Contracts.Events;

public record AuctionEnded
{
    public Guid AuctionId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string Seller { get; init; } = string.Empty;
    public string? Winner { get; init; }
    public decimal? WinningAmount { get; init; }
    public bool ItemSold { get; init; }
    public string FinalStatus { get; init; } = string.Empty;
    public DateTime EndedAt { get; init; }
}
