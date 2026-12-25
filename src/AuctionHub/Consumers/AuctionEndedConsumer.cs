using AuctionHub.Hubs;
using Contracts.Events;
using MassTransit;
using Microsoft.AspNetCore.SignalR;

namespace AuctionHub.Consumers;

public class AuctionEndedConsumer : IConsumer<AuctionEnded>
{
    private readonly IHubContext<AuctionSignalRHub> _hubContext;
    private readonly ILogger<AuctionEndedConsumer> _logger;

    public AuctionEndedConsumer(
        IHubContext<AuctionSignalRHub> hubContext,
        ILogger<AuctionEndedConsumer> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<AuctionEnded> context)
    {
        var msg = context.Message;
        var groupName = AuctionSignalRHub.GetGroupName(msg.AuctionId.ToString());

        _logger.LogInformation(
            "Broadcasting AuctionEnded for auction {AuctionId} (Status={Status}, Winner={Winner}) to group {GroupName}",
            msg.AuctionId, msg.FinalStatus, msg.Winner ?? "None", groupName);

        await _hubContext.Clients.Group(groupName).SendAsync("AuctionEnded", msg, context.CancellationToken);
    }
}
