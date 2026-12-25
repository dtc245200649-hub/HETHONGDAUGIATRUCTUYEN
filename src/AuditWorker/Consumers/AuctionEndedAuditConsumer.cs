using System.Text.Json;
using AuditWorker.Data;
using AuditWorker.Entities;
using Contracts.Events;
using MassTransit;

namespace AuditWorker.Consumers;

public class AuctionEndedAuditConsumer : IConsumer<AuctionEnded>
{
    private readonly AuditDbContext _db;
    private readonly ILogger<AuctionEndedAuditConsumer> _logger;

    public AuctionEndedAuditConsumer(AuditDbContext db, ILogger<AuctionEndedAuditConsumer> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<AuctionEnded> context)
    {
        var msg = context.Message;

        _db.AuditLogs.Add(new AuditLogRecord
        {
            Id = Guid.NewGuid(),
            AuctionId = msg.AuctionId,
            EventType = "AuctionEnded",
            Actor = string.IsNullOrWhiteSpace(msg.Winner) ? "System" : msg.Winner,
            Details = JsonSerializer.Serialize(msg),
            OccurredAt = msg.EndedAt
        });

        await _db.SaveChangesAsync(context.CancellationToken);

        _logger.LogInformation(
            "AuditWorker persisted AuctionEnded for AuctionId={AuctionId}, Status={Status}, Winner={Winner}",
            msg.AuctionId, msg.FinalStatus, msg.Winner ?? "None");
    }
}
