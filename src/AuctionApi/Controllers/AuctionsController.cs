using AuctionApi.Data;
using AuctionApi.DTOs;
using AuctionApi.Entities;
using AuctionApi.Services;
using Contracts.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuctionApi.Controllers;

[ApiController]
[Route("auctions")]
public class AuctionsController : ControllerBase
{
    private readonly AuctionDbContext _context;
    private readonly IAuctionClosingService _closingService;
    private readonly ILogger<AuctionsController> _logger;

    public AuctionsController(
        AuctionDbContext context,
        IAuctionClosingService closingService,
        ILogger<AuctionsController> logger)
    {
        _context = context;
        _closingService = closingService;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<AuctionResponse>> CreateAuction([FromBody] CreateAuctionRequest request)
    {
        var now = DateTime.UtcNow;
        var startTime = (request.StartTime ?? now).ToUniversalTime();
        var endTime = request.EndTime.ToUniversalTime();

        if (endTime <= startTime)
        {
            return BadRequest(new ApiError("INVALID_TIME_RANGE", "EndTime must be later than StartTime."));
        }

        if (endTime <= now)
        {
            return BadRequest(new ApiError("INVALID_END_TIME", "EndTime must be in the future."));
        }

        var status = startTime <= now ? AuctionStatus.Open : AuctionStatus.Scheduled;

        var auction = new Auction
        {
            Id = Guid.NewGuid(),
            ProductName = request.ProductName.Trim(),
            Description = request.Description.Trim(),
            ImageUrl = request.ImageUrl.Trim(),
            Seller = request.Seller.Trim(),
            StartingPrice = request.StartingPrice,
            ReservePrice = request.ReservePrice,
            MinIncrement = request.MinIncrement,
            CurrentPrice = request.StartingPrice,
            StartTime = startTime,
            EndTime = endTime,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.Auctions.Add(auction);
        _context.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            AuctionId = auction.Id,
            EventType = "AuctionCreated",
            Actor = auction.Seller,
            Details = $"Created auction '{auction.ProductName}' starting at {auction.StartingPrice:N0}",
            OccurredAt = now
        });

        await _context.SaveChangesAsync();

        _logger.LogInformation("Created auction {AuctionId} for product {ProductName}", auction.Id, auction.ProductName);

        var response = AuctionResponse.FromEntity(auction);
        return CreatedAtAction(nameof(GetAuctionById), new { id = auction.Id }, response);
    }

    [HttpGet]
    public async Task<ActionResult<List<AuctionResponse>>> GetAuctions(
        [FromQuery] AuctionStatus? status = null,
        [FromQuery] string? search = null)
    {
        var now = DateTime.UtcNow;
        var query = _context.Auctions.AsQueryable();

        // Activate any scheduled auctions whose StartTime has arrived
        var dueScheduled = await _context.Auctions
            .Where(a => a.Status == AuctionStatus.Scheduled && a.StartTime <= now && a.EndTime > now)
            .ToListAsync();

        if (dueScheduled.Count > 0)
        {
            foreach (var item in dueScheduled)
            {
                item.Status = AuctionStatus.Open;
                item.UpdatedAt = now;
            }
            await _context.SaveChangesAsync();
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                a.ProductName.ToLower().Contains(term) ||
                a.Description.ToLower().Contains(term) ||
                a.Seller.ToLower().Contains(term));
        }

        var auctions = await query
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        return Ok(auctions.Select(AuctionResponse.FromEntity).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AuctionResponse>> GetAuctionById(Guid id)
    {
        var auction = await _context.Auctions.FirstOrDefaultAsync(a => a.Id == id);
        if (auction is null)
        {
            return NotFound(new ApiError("AUCTION_NOT_FOUND", $"Auction {id} not found."));
        }

        var now = DateTime.UtcNow;
        if (auction.Status == AuctionStatus.Scheduled && auction.StartTime <= now && auction.EndTime > now)
        {
            auction.Status = AuctionStatus.Open;
            auction.UpdatedAt = now;
            await _context.SaveChangesAsync();
        }

        return Ok(AuctionResponse.FromEntity(auction));
    }

    [HttpPost("{id:guid}/close")]
    public async Task<ActionResult<AuctionResultResponse>> CloseAuction(Guid id, CancellationToken cancellationToken)
    {
        var closed = await _closingService.CloseAuctionAsync(id, allowEarlyClose: true, cancellationToken);
        if (closed is null)
        {
            return NotFound(new ApiError("AUCTION_NOT_FOUND", $"Auction {id} not found."));
        }

        return Ok(AuctionResultResponse.FromEntity(closed));
    }

    [HttpGet("{id:guid}/result")]
    public async Task<ActionResult<AuctionResultResponse>> GetResult(Guid id, CancellationToken cancellationToken)
    {
        var auction = await _context.Auctions.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (auction is null)
        {
            return NotFound(new ApiError("AUCTION_NOT_FOUND", $"Auction {id} not found."));
        }

        if (auction.Status is AuctionStatus.Open or AuctionStatus.Scheduled && auction.EndTime <= DateTime.UtcNow)
        {
            auction = await _closingService.CloseAuctionAsync(id, allowEarlyClose: false, cancellationToken) ?? auction;
        }

        return Ok(AuctionResultResponse.FromEntity(auction));
    }

    [HttpGet("{id:guid}/audit")]
    public async Task<ActionResult<List<AuditLogResponse>>> GetAuditLogs(Guid id)
    {
        var exists = await _context.Auctions.AnyAsync(a => a.Id == id);
        if (!exists)
        {
            return NotFound(new ApiError("AUCTION_NOT_FOUND", $"Auction {id} not found."));
        }

        var logs = await _context.AuditLogs
            .Where(l => l.AuctionId == id)
            .OrderByDescending(l => l.OccurredAt)
            .ToListAsync();

        return Ok(logs.Select(AuditLogResponse.FromEntity).ToList());
    }
}
