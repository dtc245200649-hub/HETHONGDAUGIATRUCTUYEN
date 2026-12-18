using AuctionHub.Hubs;
using Contracts.Events;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace AuctionHub.Consumers;

public class BidAcceptedConsumer : IConsumer<BidAccepted>
{
    private readonly IHubContext<AuctionSignalRHub> _hubContext;
    private readonly ILogger<BidAcceptedConsumer> _logger;

    public BidAcceptedConsumer(
        IHubContext<AuctionSignalRHub> hubContext,
        ILogger<BidAcceptedConsumer> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<BidAccepted> context)
    {
        var msg = context.Message;
        var groupName = AuctionSignalRHub.GetGroupName(msg.AuctionId.ToString());

        _logger.LogInformation(
            "Broadcasting BidAccepted for auction {AuctionId} (Bidder={Bidder}, Amount={Amount}) to group {GroupName}",
            msg.AuctionId, msg.Bidder, msg.Amount, groupName);

        await _hubContext.Clients.Group(groupName).SendAsync("BidAccepted", msg, context.CancellationToken);
    }
}
