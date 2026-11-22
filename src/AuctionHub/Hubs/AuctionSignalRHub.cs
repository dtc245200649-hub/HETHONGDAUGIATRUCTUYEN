using Microsoft.AspNetCore.SignalR;

namespace AuctionHub.Hubs;

public class AuctionSignalRHub : Hub
{
    private readonly ILogger<AuctionSignalRHub> _logger;

    public AuctionSignalRHub(ILogger<AuctionSignalRHub> logger)
    {
        _logger = logger;
    }

    public static string GetGroupName(string auctionId) => $"auction:{auctionId.ToLowerInvariant()}";

    public async Task JoinAuction(string auctionId)
    {
        if (!Guid.TryParse(auctionId, out var parsedId))
        {
            throw new HubException("Invalid auctionId format.");
        }

        var normalizedId = parsedId.ToString();
        var groupName = GetGroupName(normalizedId);

        await Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        _logger.LogInformation("Connection {ConnectionId} joined auction group {GroupName}", Context.ConnectionId, groupName);

        await Clients.Caller.SendAsync("JoinedAuction", new
        {
            AuctionId = normalizedId,
            GroupName = groupName,
            JoinedAt = DateTime.UtcNow
        });
    }

    public async Task LeaveAuction(string auctionId)
    {
        if (!Guid.TryParse(auctionId, out var parsedId))
        {
            return;
        }

        var normalizedId = parsedId.ToString();
        var groupName = GetGroupName(normalizedId);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        _logger.LogInformation("Connection {ConnectionId} left auction group {GroupName}", Context.ConnectionId, groupName);

        await Clients.Caller.SendAsync("LeftAuction", new
        {
            AuctionId = normalizedId,
            GroupName = groupName,
            LeftAt = DateTime.UtcNow
        });
    }
}
