using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AuctionApi.DTOs;
using Xunit;

namespace OnlineAuction.Tests;

public class Week3BidsApiTests : IClassFixture<AuctionApiFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public Week3BidsApiTests(AuctionApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PlaceBidAndGetBids_ShouldUpdateCurrentPriceAndReturnHistory()
    {
        var auctionRes = await _client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "Sony WH-1000XM6",
            Seller = "seller_sony",
            StartingPrice = 5000000m,
            ReservePrice = 6000000m,
            MinIncrement = 250000m,
            StartTime = DateTime.UtcNow.AddMinutes(-5),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        auctionRes.EnsureSuccessStatusCode();
        var auction = await auctionRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);
        Assert.NotNull(auction);

        var bid1Res = await _client.PostAsJsonAsync($"/auctions/{auction!.Id}/bids", new PlaceBidRequest
        {
            Bidder = "bidder_an",
            Amount = 5000000m
        });
        Assert.Equal(HttpStatusCode.Created, bid1Res.StatusCode);

        var bid2Res = await _client.PostAsJsonAsync($"/auctions/{auction.Id}/bids", new PlaceBidRequest
        {
            Bidder = "bidder_binh",
            Amount = 5500000m
        });
        Assert.Equal(HttpStatusCode.Created, bid2Res.StatusCode);

        var bidsRes = await _client.GetAsync($"/auctions/{auction.Id}/bids");
        Assert.Equal(HttpStatusCode.OK, bidsRes.StatusCode);
        var bids = await bidsRes.Content.ReadFromJsonAsync<List<BidResponse>>(JsonOptions);

        Assert.NotNull(bids);
        Assert.Equal(2, bids!.Count);
        Assert.Equal("bidder_binh", bids[0].Bidder);
        Assert.Equal(5500000m, bids[0].Amount);

        var updatedAuction = await _client.GetFromJsonAsync<AuctionResponse>($"/auctions/{auction.Id}", JsonOptions);
        Assert.Equal(5500000m, updatedAuction!.CurrentPrice);
        Assert.Equal("bidder_binh", updatedAuction.CurrentHighestBidder);
        Assert.Equal(2, updatedAuction.BidCount);
    }

    [Fact]
    public async Task PlaceBid_TooLowOrBySeller_ShouldReturnBadRequest()
    {
        var auctionRes = await _client.PostAsJsonAsync("/auctions", new CreateAuctionRequest
        {
            ProductName = "Mechanical Keyboard",
            Seller = "owner_01",
            StartingPrice = 2000000m,
            MinIncrement = 100000m,
            StartTime = DateTime.UtcNow.AddMinutes(-2),
            EndTime = DateTime.UtcNow.AddHours(1)
        });
        var auction = await auctionRes.Content.ReadFromJsonAsync<AuctionResponse>(JsonOptions);

        var selfBid = await _client.PostAsJsonAsync($"/auctions/{auction!.Id}/bids", new PlaceBidRequest
        {
            Bidder = "owner_01",
            Amount = 2500000m
        });
        Assert.Equal(HttpStatusCode.BadRequest, selfBid.StatusCode);

        var lowBid = await _client.PostAsJsonAsync($"/auctions/{auction.Id}/bids", new PlaceBidRequest
        {
            Bidder = "buyer_02",
            Amount = 1900000m
        });
        Assert.Equal(HttpStatusCode.BadRequest, lowBid.StatusCode);
    }
}
