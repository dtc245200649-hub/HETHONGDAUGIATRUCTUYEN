using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuctionApi;
using AuctionApi.DTOs;
using Contracts.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace OnlineAuction.Tests;

public class AuctionApiFactory : WebApplicationFactory<AuctionApiEntryPoint>
{
    private readonly string _dbName = $"AuctionTestDb_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DatabaseProvider", "InMemory");
        builder.UseSetting("InMemoryDatabaseName", _dbName);
        builder.UseSetting("UseLocalBidValidation", "true");
        builder.UseSetting("UseInMemoryBus", "true");
    }
}

public class Week1AuctionTests : IClassFixture<AuctionApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public Week1AuctionTests(AuctionApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateAndGetAuction_ShouldPersistAndReturnAuction()
    {
        var request = new CreateAuctionRequest
        {
            ProductName = "iPhone 17 Pro Max",
            Description = "Brand new 512GB",
            Seller = "seller_01",
            StartingPrice = 20000000m,
            ReservePrice = 25000000m,
            MinIncrement = 500000m,
            StartTime = DateTime.UtcNow.AddMinutes(-1),
            EndTime = DateTime.UtcNow.AddHours(3)
        };

        var createRes = await _client.PostAsJsonAsync("/auctions", request);
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);

        var created = await createRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("iPhone 17 Pro Max", created!.ProductName);
        Assert.Equal(AuctionStatus.Open, created.Status);
        Assert.Equal(20000000m, created.CurrentPrice);

        var getAllRes = await _client.GetAsync("/auctions");
        Assert.Equal(HttpStatusCode.OK, getAllRes.StatusCode);
        var list = await getAllRes.Content.ReadFromJsonAsync<List<AuctionResponse>>(JsonOptions);
        Assert.NotNull(list);
        Assert.Contains(list!, a => a.Id == created.Id);

        var getOneRes = await _client.GetAsync($"/auctions/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getOneRes.StatusCode);
        var fetched = await getOneRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);
        Assert.Equal(created.Id, fetched!.Id);
    }

    [Fact]
    public async Task CreateAuction_WithInvalidEndTime_ShouldReturnBadRequest()
    {
        var request = new CreateAuctionRequest
        {
            ProductName = "Invalid Item",
            Seller = "seller_01",
            StartingPrice = 1000m,
            EndTime = DateTime.UtcNow.AddMinutes(-10)
        };

        var response = await _client.PostAsJsonAsync("/auctions", request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
