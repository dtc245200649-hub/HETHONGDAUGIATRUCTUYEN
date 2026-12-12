using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuctionApi;
using AuctionApi.DTOs;
using Contracts.Events;
using Contracts.Grpc;
using Contracts.Models;
using Grpc.Core;
using Grpc.Net.Client;
using MassTransit;
using MassTransit.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OnlineAuction.Tests;

public class ResilienceAndContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task PlaceBid_WithSameIdempotencyKey_ShouldReturnCachedBidWithoutDuplicatePublish()
    {
        var dbName = $"IdempotencyDb_{Guid.NewGuid():N}";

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
            ProductName = "Idempotency Watch",
            Seller = "seller_watch",
            StartingPrice = 1000000m,
            MinIncrement = 100000m,
            StartTime = DateTime.UtcNow.AddMinutes(-2),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        var auction = await createRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);
        var key = Guid.NewGuid().ToString();

        using var req1 = new HttpRequestMessage(HttpMethod.Post, $"/auctions/{auction!.Id}/bids")
        {
            Content = JsonContent.Create(new PlaceBidRequest { Bidder = "bidder_retry", Amount = 1000000m })
        };
        req1.Headers.Add("Idempotency-Key", key);
        var res1 = await client.SendAsync(req1);
        Assert.Equal(HttpStatusCode.Created, res1.StatusCode);
        var bid1 = await res1.Content.ReadFromJsonAsync<BidResponse>(JsonOptions);

        // Retry with same Idempotency-Key and identical payload
        using var req2 = new HttpRequestMessage(HttpMethod.Post, $"/auctions/{auction.Id}/bids")
        {
            Content = JsonContent.Create(new PlaceBidRequest { Bidder = "bidder_retry", Amount = 1000000m })
        };
        req2.Headers.Add("Idempotency-Key", key);
        var res2 = await client.SendAsync(req2);
        Assert.Equal(HttpStatusCode.OK, res2.StatusCode);
        var bid2 = await res2.Content.ReadFromJsonAsync<BidResponse>(JsonOptions);

        Assert.Equal(bid1!.Id, bid2!.Id);

        // Verify BidCount only incremented once
        var fetchedAuction = await client.GetFromJsonAsync<AuctionResponse>($"/auctions/{auction.Id}", JsonOptions);
        Assert.Equal(1, fetchedAuction!.BidCount);

        // Reusing the same Idempotency-Key with a different payload must return 409 Conflict ApiError
        using var req3 = new HttpRequestMessage(HttpMethod.Post, $"/auctions/{auction.Id}/bids")
        {
            Content = JsonContent.Create(new PlaceBidRequest { Bidder = "bidder_retry", Amount = 1200000m })
        };
        req3.Headers.Add("Idempotency-Key", key);
        var res3 = await client.SendAsync(req3);
        Assert.Equal(HttpStatusCode.Conflict, res3.StatusCode);
        var error3 = await res3.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("IDEMPOTENCY_KEY_CONFLICT", error3!.Code);

        var publishedCount = 0;
        await foreach (var _ in harness.Published.SelectAsync<BidAccepted>())
        {
            publishedCount++;
        }
        Assert.Equal(1, publishedCount);

        await harness.Stop();
    }

    [Fact]
    public async Task PlaceBid_WhenGrpcValidationServiceUnavailable_ShouldReturn503ApiError()
    {
        var dbName = $"GrpcDownDb_{Guid.NewGuid():N}";

        await using var factory = new WebApplicationFactory<AuctionApiEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DatabaseProvider", "InMemory");
                builder.UseSetting("InMemoryDatabaseName", dbName);
                builder.UseSetting("UseLocalBidValidation", "false");
                builder.UseSetting("UseInMemoryBus", "true");
                builder.UseSetting("EnableAuctionClosingWorker", "false");
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton(_ =>
                    {
                        var channel = GrpcChannel.ForAddress("http://127.0.0.1:59999");
                        return new BidValidationGrpc.BidValidationGrpcClient(channel);
                    });
                });
            });

        var client = factory.CreateClient();

        var createRes = await client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "Resilience Item",
            Seller = "seller_r",
            StartingPrice = 1000000m,
            MinIncrement = 100000m,
            StartTime = DateTime.UtcNow.AddMinutes(-2),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        var auction = await createRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);

        var bidRes = await client.PostAsJsonAsync($"/auctions/{auction!.Id}/bids", new PlaceBidRequest
        {
            Bidder = "buyer_r",
            Amount = 1000000m
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, bidRes.StatusCode);
        var error = await bidRes.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("VALIDATION_SERVICE_UNAVAILABLE", error!.Code);
    }

    [Fact]
    public async Task GetNonExistentAuction_ShouldReturnStructuredApiError()
    {
        await using var factory = new AuctionApiFactory();
        var client = factory.CreateClient();

        var res = await client.GetAsync($"/auctions/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);

        var error = await res.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
        Assert.Equal("AUCTION_NOT_FOUND", error!.Code);
    }
}
