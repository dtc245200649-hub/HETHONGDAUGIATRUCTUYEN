using System.Text.Json;
using AuditWorker.Data;
using AuditWorker.Entities;
using Contracts.Events;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace AuditWorker.Consumers;

public class BidAcceptedAuditConsumer : IConsumer<BidAccepted>
{
    private readonly AuditDbContext _db;
    private readonly ILogger<BidAcceptedAuditConsumer> _logger;

    public BidAcceptedAuditConsumer(AuditDbContext db, ILogger<BidAcceptedAuditConsumer> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<BidAccepted> context)
    {
        var msg = context.Message;

        var alreadyRecorded = await _db.BidHistories
            .AnyAsync(b => b.Id == msg.BidId, context.CancellationToken);

        if (!alreadyRecorded)
        {
            _db.BidHistories.Add(new BidHistoryRecord
            {
                Id = msg.BidId,
                AuctionId = msg.AuctionId,
                Bidder = msg.Bidder,
                Amount = msg.Amount,
                BidTime = msg.BidTime,
                Status = "Accepted"
            });
        }

        _db.AuditLogs.Add(new AuditLogRecord
        {
            Id = Guid.NewGuid(),
            AuctionId = msg.AuctionId,
            EventType = "BidAccepted",
            Actor = msg.Bidder,
            Details = JsonSerializer.Serialize(msg),
            OccurredAt = msg.BidTime
        });

        await _db.SaveChangesAsync(context.CancellationToken);

        _logger.LogInformation(
            "AuditWorker persisted BidAccepted for BidId={BidId}, AuctionId={AuctionId}, Amount={Amount}",
            msg.BidId, msg.AuctionId, msg.Amount);
    }
}
