using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuctionApi.Entities;

[Table("BidHistories")]
public class BidHistory
{
    public Guid Id { get; set; }
    public Guid AuctionId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Bidder { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public DateTime BidTime { get; set; } = DateTime.UtcNow;

    [MaxLength(50)]
    public string Status { get; set; } = "Accepted";

    public Auction? Auction { get; set; }
}
