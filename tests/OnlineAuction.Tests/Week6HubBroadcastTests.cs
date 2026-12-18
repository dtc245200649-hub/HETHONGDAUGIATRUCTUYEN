using Contracts.Events;
using MassTransit;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OnlineAuction.Tests;

public class Week6HubBroadcastTests : IClassFixture<AuctionHubFactory>
{
    private readonly AuctionHubFactory _factory;

    public Week6HubBroadcastTests(AuctionHubFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task BidAcceptedEvent_ShouldBroadcastViaSignalR_ToJoinedClients()
    {
        var auctionId = Guid.NewGuid();
        var receivedTcs = new TaskCompletionSource<BidAccepted>(TaskCreationOptions.RunContinuationsAsynchronously);

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/auction", options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
            })
            .Build();

        connection.On<BidAccepted>("BidAccepted", msg =>
        {
            receivedTcs.TrySetResult(msg);
        });

        await connection.StartAsync();
        await connection.InvokeAsync("JoinAuction", auctionId.ToString());

        // Publish BidAccepted event on the Hub's bus (simulating RabbitMQ delivery to AuctionHub)
        using (var scope = _factory.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
            await publisher.Publish(new BidAccepted
            {
                BidId = Guid.NewGuid(),
                AuctionId = auctionId,
                ProductName = "MacBook Pro",
                Bidder = "bidder_realtime",
                Amount = 26000000m,
                PreviousPrice = 25000000m,
                BidCount = 1,
                BidTime = DateTime.UtcNow
            });
        }

        var broadcast = await receivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(auctionId, broadcast.AuctionId);
        Assert.Equal("bidder_realtime", broadcast.Bidder);
        Assert.Equal(26000000m, broadcast.Amount);

        await connection.DisposeAsync();
    }
}
