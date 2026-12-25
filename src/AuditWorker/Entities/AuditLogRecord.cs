using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AuditWorker.Entities;

[Table("AuditLogs")]
public class AuditLogRecord
{
    public Guid Id { get; set; }
    public Guid AuctionId { get; set; }

    [Required]
    [MaxLength(100)]
    public string EventType { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Actor { get; set; } = string.Empty;

    public string Details { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
