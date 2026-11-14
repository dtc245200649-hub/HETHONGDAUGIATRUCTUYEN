using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Contracts.Models;

namespace AuctionApi.Entities;

[Table("Auctions")]
public class Auction
{
    public Guid Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(500)]
    public string ImageUrl { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Seller { get; set; } = string.Empty;

    public decimal StartingPrice { get; set; }
    public decimal ReservePrice { get; set; }
    public decimal MinIncrement { get; set; } = 10000m;
    public decimal CurrentPrice { get; set; }

    [MaxLength(100)]
    public string? CurrentHighestBidder { get; set; }

    public int BidCount { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public AuctionStatus Status { get; set; } = AuctionStatus.Open;

    [MaxLength(100)]
    public string? Winner { get; set; }

    public decimal? WinningAmount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int Version { get; set; } = 1;

    public ICollection<BidHistory> Bids { get; set; } = new List<BidHistory>();
}
