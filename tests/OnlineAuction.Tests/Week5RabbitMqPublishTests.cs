using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuctionApi;
using AuctionApi.DTOs;
using Contracts.Events;
using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OnlineAuction.Tests;

public class Week5RabbitMqPublishTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task ValidBid_ShouldPublishBidAcceptedEventViaMassTransit()
    {
        var dbName = $"Week5TestDb_{Guid.NewGuid():N}";

        await using var factory = new WebApplicationFactory<AuctionApiEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DatabaseProvider", "InMemory");
                builder.UseSetting("InMemoryDatabaseName", dbName);
                builder.UseSetting("UseLocalBidValidation", "true");
                builder.UseSetting("UseInMemoryBus", "true");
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
            ProductName = "Keychron Q1 Pro",
            Seller = "seller_kb",
            StartingPrice = 3000000m,
            MinIncrement = 200000m,
            StartTime = DateTime.UtcNow.AddMinutes(-1),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        createRes.EnsureSuccessStatusCode();
        var auction = await createRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);

        var bidRes = await client.PostAsJsonAsync($"/auctions/{auction!.Id}/bids", new PlaceBidRequest
        {
            Bidder = "bidder_hoa",
            Amount = 3200000m
        });
        Assert.Equal(HttpStatusCode.Created, bidRes.StatusCode);

        Assert.True(await harness.Published.Any<BidAccepted>(x =>
            x.Context.Message.AuctionId == auction.Id &&
            x.Context.Message.Bidder == "bidder_hoa" &&
            x.Context.Message.Amount == 3200000m &&
            x.Context.Message.PreviousPrice == 3000000m &&
            x.Context.Message.BidCount == 1));

        await harness.Stop();
    }
}
