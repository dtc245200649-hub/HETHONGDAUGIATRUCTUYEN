using System.ComponentModel.DataAnnotations.Schema;
using Contracts.Models;

namespace BidValidationService.Models;

[Table("Auctions")]
public class AuctionSnapshot
{
    public Guid Id { get; set; }
    public string Seller { get; set; } = string.Empty;
    public decimal StartingPrice { get; set; }
    public decimal MinIncrement { get; set; }
    public decimal CurrentPrice { get; set; }
    public int BidCount { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public AuctionStatus Status { get; set; }
}
