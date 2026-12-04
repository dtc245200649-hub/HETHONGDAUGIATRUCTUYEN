using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuctionApi;
using AuctionApi.DTOs;
using BidValidationService;
using BidValidationService.Data;
using BidValidationService.Models;
using BidValidationService.Services;
using Contracts.Grpc;
using Contracts.Models;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace OnlineAuction.Tests;

public class Week4GrpcValidationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public void BidValidationEvaluator_ShouldEnforceAllBusinessRules()
    {
        var now = DateTime.UtcNow;
        var openAuction = new AuctionSnapshot
        {
            Id = Guid.NewGuid(),
            Seller = "seller_a",
            StartingPrice = 1000m,
            MinIncrement = 100m,
            CurrentPrice = 1000m,
            BidCount = 0,
            StartTime = now.AddMinutes(-5),
            EndTime = now.AddMinutes(30),
            Status = AuctionStatus.Open
        };

        Assert.True(BidValidationEvaluator.Evaluate(openAuction, "buyer_b", 1000m, now).IsValid);
        Assert.False(BidValidationEvaluator.Evaluate(openAuction, "seller_a", 1200m, now).IsValid);
        Assert.False(BidValidationEvaluator.Evaluate(openAuction, "buyer_b", 900m, now).IsValid);

        openAuction.BidCount = 1;
        openAuction.CurrentPrice = 1000m;
        Assert.False(BidValidationEvaluator.Evaluate(openAuction, "buyer_c", 1050m, now).IsValid);
        Assert.True(BidValidationEvaluator.Evaluate(openAuction, "buyer_c", 1100m, now).IsValid);

        Assert.Equal("AUCTION_ENDED",
            BidValidationEvaluator.Evaluate(openAuction, "buyer_c", 1500m, now.AddHours(1)).ErrorCode);
    }

    [Fact]
    public async Task AuctionApi_CallsBidValidationServiceViaGrpc_AndAcceptsOrRejectsBids()
    {
        var sharedDbName = $"GrpcSharedDb_{Guid.NewGuid():N}";

        await using var validationFactory = new WebApplicationFactory<BidValidationEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DatabaseProvider", "InMemory");
                builder.UseSetting("InMemoryDatabaseName", sharedDbName);
            });

        await using var auctionApiFactory = new WebApplicationFactory<AuctionApiEntryPoint>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("DatabaseProvider", "InMemory");
                builder.UseSetting("InMemoryDatabaseName", sharedDbName);
                builder.UseSetting("UseLocalBidValidation", "false");
                builder.UseSetting("UseInMemoryBus", "true");
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton(_ =>
                    {
                        var handler = validationFactory.Server.CreateHandler();
                        var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions
                        {
                            HttpHandler = handler
                        });
                        return new BidValidationGrpc.BidValidationGrpcClient(channel);
                    });
                });
            });

        var client = auctionApiFactory.CreateClient();

        // Create an auction via AuctionApi
        var createRes = await client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "gRPC Test Laptop",
            Seller = "grpc_seller",
            StartingPrice = 10000000m,
            ReservePrice = 12000000m,
            MinIncrement = 500000m,
            StartTime = DateTime.UtcNow.AddMinutes(-5),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        createRes.EnsureSuccessStatusCode();
        var auction = await createRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);
        Assert.NotNull(auction);

        // Sync snapshot into BidValidationService's ValidationDbContext (in production both share PostgreSQL)
        using (var scope = validationFactory.Services.CreateScope())
        {
            var valDb = scope.ServiceProvider.GetRequiredService<ValidationDbContext>();
            valDb.Auctions.Add(new AuctionSnapshot
            {
                Id = auction!.Id,
                Seller = auction.Seller,
                StartingPrice = auction.StartingPrice,
                MinIncrement = auction.MinIncrement,
                CurrentPrice = auction.CurrentPrice,
                BidCount = auction.BidCount,
                StartTime = auction.StartTime,
                EndTime = auction.EndTime,
                Status = auction.Status
            });
            await valDb.SaveChangesAsync();
        }

        // Valid bid via gRPC
        var validBidRes = await client.PostAsJsonAsync($"/auctions/{auction!.Id}/bids", new PlaceBidRequest
        {
            Bidder = "grpc_bidder_1",
            Amount = 10000000m
        });
        Assert.Equal(HttpStatusCode.Created, validBidRes.StatusCode);

        // Invalid self-bid rejected by BidValidationService via gRPC
        var invalidBidRes = await client.PostAsJsonAsync($"/auctions/{auction.Id}/bids", new PlaceBidRequest
        {
            Bidder = "grpc_seller",
            Amount = 12000000m
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalidBidRes.StatusCode);
    }
}
