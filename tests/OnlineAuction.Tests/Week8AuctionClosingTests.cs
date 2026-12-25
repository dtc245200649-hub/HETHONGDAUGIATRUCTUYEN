using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuctionApi;
using AuctionApi.DTOs;
using Contracts.Events;
using Contracts.Models;
using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OnlineAuction.Tests;

public class Week8AuctionClosingTests : IClassFixture<AuctionHubFactory>
{
    private readonly AuctionHubFactory _hubFactory;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public Week8AuctionClosingTests(AuctionHubFactory hubFactory)
    {
        _hubFactory = hubFactory;
    }

    [Fact]
    public async Task CloseAuction_WithWinningBidMeetingReserve_ShouldDetermineWinnerAndPublishAuctionEnded()
    {
        var dbName = $"Week8WinDb_{Guid.NewGuid():N}";

        await using var factory = new WebApplicationFactory<AuctionApiEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DatabaseProvider", "InMemory");
                builder.UseSetting("InMemoryDatabaseName", dbName);
                builder.UseSetting("UseLocalBidValidation", "true");
                builder.UseSetting("UseInMemoryBus", "true");
                builder.UseSetting("EnableAuctionClosingWorker", "false");
                builder.ConfigureTestServices(services =>
                {
                    services.AddMassTransitTestHarness();
                });
            });

        var harness = factory.Services.GetRequiredService<ITestHarness>();
        await harness.Start();

        var client = factory.CreateClient();

        var createRes = await client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "Omega Seamaster 300M",
            Seller = "watch_seller",
            StartingPrice = 50000000m,
            ReservePrice = 60000000m,
            MinIncrement = 2000000m,
            StartTime = DateTime.UtcNow.AddMinutes(-5),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        var auction = await createRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);

        await client.PostAsJsonAsync($"/auctions/{auction!.Id}/bids", new PlaceBidRequest
        {
            Bidder = "bidder_one",
            Amount = 55000000m
        });
        await client.PostAsJsonAsync($"/auctions/{auction.Id}/bids", new PlaceBidRequest
        {
            Bidder = "bidder_winner",
            Amount = 62000000m
        });

        var closeRes = await client.PostAsync($"/auctions/{auction.Id}/close", null);
        Assert.Equal(HttpStatusCode.OK, closeRes.StatusCode);

        var result = await closeRes.Content.ReadFromJsonAsync<AuctionResultResponse>(JsonOptions);
        Assert.NotNull(result);
        Assert.True(result!.IsEnded);
        Assert.True(result.ItemSold);
        Assert.Equal(AuctionStatus.Finished, result.Status);
        Assert.Equal("bidder_winner", result.Winner);
        Assert.Equal(62000000m, result.WinningAmount);

        var lookupRes = await client.GetFromJsonAsync<AuctionResultResponse>($"/auctions/{auction.Id}/result", JsonOptions);
        Assert.Equal("bidder_winner", lookupRes!.Winner);
        Assert.Equal(62000000m, lookupRes.WinningAmount);

        Assert.True(await harness.Published.Any<AuctionEnded>(x =>
            x.Context.Message.AuctionId == auction.Id &&
            x.Context.Message.Winner == "bidder_winner" &&
            x.Context.Message.WinningAmount == 62000000m &&
            x.Context.Message.ItemSold));

        await harness.Stop();
    }

    [Fact]
    public async Task CloseAuction_WhenReserveNotMetOrNoBids_ShouldSetExpectedStatus()
    {
        var dbName = $"Week8StatusDb_{Guid.NewGuid():N}";

        await using var factory = new WebApplicationFactory<AuctionApiEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DatabaseProvider", "InMemory");
                builder.UseSetting("InMemoryDatabaseName", dbName);
                builder.UseSetting("UseLocalBidValidation", "true");
                builder.UseSetting("UseInMemoryBus", "true");
                builder.UseSetting("EnableAuctionClosingWorker", "false");
            });

        var client = factory.CreateClient();

        // Case 1: Reserve not met
        var res1 = await client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "Vintage Leica M6",
            Seller = "seller_cam",
            StartingPrice = 10000000m,
            ReservePrice = 20000000m,
            MinIncrement = 1000000m,
            StartTime = DateTime.UtcNow.AddMinutes(-2),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        var a1 = await res1.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);
        await client.PostAsJsonAsync($"/auctions/{a1!.Id}/bids", new PlaceBidRequest { Bidder = "bidder_low", Amount = 12000000m });

        var close1 = await client.PostAsync($"/auctions/{a1.Id}/close", null);
        var result1 = await close1.Content.ReadFromJsonAsync<AuctionResultResponse>(JsonOptions);
        Assert.Equal(AuctionStatus.ReserveNotMet, result1!.Status);
        Assert.False(result1.ItemSold);
        Assert.Null(result1.Winner);

        // Case 2: No bids
        var res2 = await client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "Unbid Item",
            Seller = "seller_x",
            StartingPrice = 5000000m,
            ReservePrice = 5000000m,
            MinIncrement = 500000m,
            StartTime = DateTime.UtcNow.AddMinutes(-2),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        var a2 = await res2.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);

        var close2 = await client.PostAsync($"/auctions/{a2!.Id}/close", null);
        var result2 = await close2.Content.ReadFromJsonAsync<AuctionResultResponse>(JsonOptions);
        Assert.Equal(AuctionStatus.NoBids, result2!.Status);
        Assert.False(result2.ItemSold);
        Assert.Null(result2.Winner);
        Assert.Null(result2.WinningAmount);
    }

    [Fact]
    public async Task AuctionEndedEvent_ShouldBroadcastViaSignalR_ToJoinedClients()
    {
        var auctionId = Guid.NewGuid();
        var receivedTcs = new TaskCompletionSource<AuctionEnded>(TaskCreationOptions.RunContinuationsAsynchronously);

        var connection = new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/auction", options =>
            {
                options.HttpMessageHandlerFactory = _ => _hubFactory.Server.CreateHandler();
            })
            .Build();

        connection.On<AuctionEnded>("AuctionEnded", msg =>
        {
            receivedTcs.TrySetResult(msg);
        });

        await connection.StartAsync();
        await connection.InvokeAsync("JoinAuction", auctionId.ToString());

        using (var scope = _hubFactory.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
            await publisher.Publish(new AuctionEnded
            {
                AuctionId = auctionId,
                ProductName = "Omega Seamaster",
                Seller = "watch_seller",
                Winner = "bidder_winner",
                WinningAmount = 62000000m,
                ItemSold = true,
                FinalStatus = "Finished",
                EndedAt = DateTime.UtcNow
            });
        }

        var broadcast = await receivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(auctionId, broadcast.AuctionId);
        Assert.Equal("bidder_winner", broadcast.Winner);
        Assert.True(broadcast.ItemSold);

        await connection.DisposeAsync();
    }
}
