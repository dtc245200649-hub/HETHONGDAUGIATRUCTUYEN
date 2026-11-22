using System.Text.Json;
using AuctionHub;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace OnlineAuction.Tests;

public class AuctionHubFactory : WebApplicationFactory<AuctionHubEntryPoint>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("UseInMemoryBus", "true");
    }
}

public class Week2SignalRTests : IClassFixture<AuctionHubFactory>
{
    private readonly AuctionHubFactory _factory;

    public Week2SignalRTests(AuctionHubFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Client_CanJoinAndLeaveAuctionGroup_ViaSignalR()
    {
        var auctionId = Guid.NewGuid().ToString();
        var joinedTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var leftTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/auction", options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
            })
            .Build();

        connection.On<JsonElement>("JoinedAuction", payload =>
        {
            joinedTcs.TrySetResult(payload.GetProperty("auctionId").GetString() ?? string.Empty);
        });

        connection.On<JsonElement>("LeftAuction", payload =>
        {
            leftTcs.TrySetResult(payload.GetProperty("auctionId").GetString() ?? string.Empty);
        });

        await connection.StartAsync();

        await connection.InvokeAsync("JoinAuction", auctionId);
        var joinedId = await joinedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(auctionId, joinedId);

        await connection.InvokeAsync("LeaveAuction", auctionId);
        var leftId = await leftTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(auctionId, leftId);

        await connection.DisposeAsync();
    }
}
