using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuctionApi.Entities;

[Table("IdempotencyRecords")]
public class IdempotencyRecord
{
    public Guid Id { get; set; }
    public Guid AuctionId { get; set; }

    [Required]
    [MaxLength(128)]
    public string IdempotencyKey { get; set; } = string.Empty;

    public Guid BidId { get; set; }

    [Required]
    [MaxLength(100)]
    public string Bidder { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public DateTime BidTime { get; set; }

    [MaxLength(50)]
    public string Status { get; set; } = "Accepted";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
