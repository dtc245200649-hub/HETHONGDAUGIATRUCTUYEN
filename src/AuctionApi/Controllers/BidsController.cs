using AuctionApi.Data;
using AuctionApi.DTOs;
using AuctionApi.Entities;
using AuctionApi.Services;
using Contracts.Events;
using Contracts.Models;
using MassTransit;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuctionApi.Controllers;

[ApiController]
[Route("auctions/{auctionId:guid}/bids")]
public class BidsController : ControllerBase
{
    private readonly AuctionDbContext _context;
    private readonly IBidValidationClient _validationClient;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BidsController> _logger;

    public BidsController(
        AuctionDbContext context,
        IBidValidationClient validationClient,
        IPublishEndpoint publishEndpoint,
        IConfiguration configuration,
        ILogger<BidsController> logger)
    {
        _context = context;
        _validationClient = validationClient;
        _publishEndpoint = publishEndpoint;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<List<BidResponse>>> GetBids(Guid auctionId)
    {
        var exists = await _context.Auctions.AnyAsync(a => a.Id == auctionId);
        if (!exists)
        {
            return NotFound(new ApiError("AUCTION_NOT_FOUND", $"Auction {auctionId} not found."));
        }

        var bids = await _context.BidHistories
            .Where(b => b.AuctionId == auctionId)
            .OrderByDescending(b => b.BidTime)
            .ThenByDescending(b => b.Amount)
            .ToListAsync();

        return Ok(bids.Select(BidResponse.FromEntity).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<BidResponse>> PlaceBid(
        Guid auctionId,
        [FromBody] PlaceBidRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var bidder = request.Bidder.Trim();
        if (string.IsNullOrWhiteSpace(bidder))
        {
            return BadRequest(new ApiError("INVALID_BIDDER", "Bidder name is required."));
        }

        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (normalizedKey is not null)
        {
            if (normalizedKey.Length > 128)
            {
                return BadRequest(new ApiError("INVALID_IDEMPOTENCY_KEY", "Idempotency-Key must not exceed 128 characters."));
            }

            var existingRecord = await _context.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.AuctionId == auctionId && r.IdempotencyKey == normalizedKey, cancellationToken);

            if (existingRecord is not null)
            {
                if (!string.Equals(existingRecord.Bidder, bidder, StringComparison.Ordinal) ||
                    existingRecord.Amount != request.Amount)
                {
                    return Conflict(new ApiError(
                        "IDEMPOTENCY_KEY_CONFLICT",
                        "Idempotency-Key was already used with a different bidder or amount."));
                }

                _logger.LogInformation(
                    "Returning cached idempotent response for BidId={BidId} on auction {AuctionId}",
                    existingRecord.BidId, auctionId);

                return Ok(new BidResponse(
                    existingRecord.BidId,
                    existingRecord.AuctionId,
                    existingRecord.Bidder,
                    existingRecord.Amount,
                    existingRecord.BidTime,
                    existingRecord.Status));
            }
        }

        var validation = await _validationClient.ValidateBidAsync(auctionId, bidder, request.Amount, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ErrorCode switch
            {
                "AUCTION_NOT_FOUND" => NotFound(new ApiError(validation.ErrorCode, validation.Message)),
                "VALIDATION_TIMEOUT" => StatusCode(
                    StatusCodes.Status504GatewayTimeout,
                    new ApiError(validation.ErrorCode, validation.Message)),
                "VALIDATION_SERVICE_UNAVAILABLE" => StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    new ApiError(validation.ErrorCode, validation.Message)),
                _ => BadRequest(new ApiError(
                    validation.ErrorCode,
                    validation.Message,
                    validation.MinimumRequiredAmount))
            };
        }

        var auction = await _context.Auctions.FirstOrDefaultAsync(a => a.Id == auctionId, cancellationToken);
        if (auction is null)
        {
            return NotFound(new ApiError("AUCTION_NOT_FOUND", $"Auction {auctionId} not found."));
        }

        var now = DateTime.UtcNow;
        var previousPrice = auction.CurrentPrice;
        var bidId = Guid.NewGuid();

        var bid = new BidHistory
        {
            Id = bidId,
            AuctionId = auctionId,
            Bidder = bidder,
            Amount = request.Amount,
            BidTime = now,
            Status = "Accepted"
        };

        auction.CurrentPrice = request.Amount;
        auction.CurrentHighestBidder = bidder;
        auction.BidCount += 1;
        auction.UpdatedAt = now;
        auction.Version += 1;

        var persistDirectly = _configuration.GetValue("PersistBidHistoryDirectly", true);
        if (persistDirectly)
        {
            _context.BidHistories.Add(bid);
        }

        if (normalizedKey is not null)
        {
            _context.IdempotencyRecords.Add(new IdempotencyRecord
            {
                Id = Guid.NewGuid(),
                AuctionId = auctionId,
                IdempotencyKey = normalizedKey,
                BidId = bidId,
                Bidder = bidder,
                Amount = request.Amount,
                BidTime = now,
                Status = bid.Status,
                CreatedAt = now
            });
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new ApiError(
                "CONCURRENCY_CONFLICT",
                "Auction was updated by another bidder. Please place your bid again."));
        }
        catch (DbUpdateException) when (normalizedKey is not null)
        {
            var racedRecord = await _context.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.AuctionId == auctionId && r.IdempotencyKey == normalizedKey, cancellationToken);

            if (racedRecord is not null &&
                string.Equals(racedRecord.Bidder, bidder, StringComparison.Ordinal) &&
                racedRecord.Amount == request.Amount)
            {
                return Ok(new BidResponse(
                    racedRecord.BidId,
                    racedRecord.AuctionId,
                    racedRecord.Bidder,
                    racedRecord.Amount,
                    racedRecord.BidTime,
                    racedRecord.Status));
            }

            throw;
        }

        var bidAcceptedEvent = new BidAccepted
        {
            BidId = bidId,
            AuctionId = auctionId,
            ProductName = auction.ProductName,
            Bidder = bidder,
            Amount = request.Amount,
            PreviousPrice = previousPrice,
            BidCount = auction.BidCount,
            BidTime = now
        };

        await _publishEndpoint.Publish(bidAcceptedEvent, cancellationToken);

        _logger.LogInformation(
            "Accepted bid {BidId} of {Amount} by {Bidder} on auction {AuctionId} and published BidAccepted event",
            bidId, request.Amount, bidder, auctionId);

        return CreatedAtAction(nameof(GetBids), new { auctionId }, BidResponse.FromEntity(bid));
    }
}
