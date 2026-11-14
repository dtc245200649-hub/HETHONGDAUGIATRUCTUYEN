using System.ComponentModel.DataAnnotations;
using AuctionApi.Entities;
using Contracts.Models;

namespace AuctionApi.DTOs;

public record CreateAuctionRequest
{
    [Required]
    [MaxLength(200)]
    public string ProductName { get; init; } = string.Empty;

    [MaxLength(2000)]
    public string Description { get; init; } = string.Empty;

    [MaxLength(500)]
    public string ImageUrl { get; init; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Seller { get; init; } = string.Empty;

    [Range(0, double.MaxValue)]
    public decimal StartingPrice { get; init; }

    [Range(0, double.MaxValue)]
    public decimal ReservePrice { get; init; }

    [Range(1, double.MaxValue)]
    public decimal MinIncrement { get; init; } = 10000m;

    public DateTime? StartTime { get; init; }

    [Required]
    public DateTime EndTime { get; init; }
}

public record AuctionResponse(
    Guid Id,
    string ProductName,
    string Description,
    string ImageUrl,
    string Seller,
    decimal StartingPrice,
    decimal ReservePrice,
    decimal MinIncrement,
    decimal CurrentPrice,
    string? CurrentHighestBidder,
    int BidCount,
    DateTime StartTime,
    DateTime EndTime,
    AuctionStatus Status,
    string? Winner,
    decimal? WinningAmount,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static AuctionResponse FromEntity(Auction auction) => new(
        auction.Id,
        auction.ProductName,
        auction.Description,
        auction.ImageUrl,
        auction.Seller,
        auction.StartingPrice,
        auction.ReservePrice,
        auction.MinIncrement,
        auction.CurrentPrice,
        auction.CurrentHighestBidder,
        auction.BidCount,
        auction.StartTime,
        auction.EndTime,
        auction.Status,
        auction.Winner,
        auction.WinningAmount,
        auction.CreatedAt,
        auction.UpdatedAt);
}

public record AuditLogResponse(
    Guid Id,
    Guid AuctionId,
    string EventType,
    string Actor,
    string Details,
    DateTime OccurredAt)
{
    public static AuditLogResponse FromEntity(AuditLog log) => new(
        log.Id,
        log.AuctionId,
        log.EventType,
        log.Actor,
        log.Details,
        log.OccurredAt);
}

public record AuctionResultResponse(
    Guid AuctionId,
    string ProductName,
    string Seller,
    AuctionStatus Status,
    bool IsEnded,
    bool ItemSold,
    string? Winner,
    decimal? WinningAmount,
    decimal ReservePrice,
    int BidCount,
    DateTime EndTime)
{
    public static AuctionResultResponse FromEntity(Auction auction)
    {
        var isEnded = auction.Status is AuctionStatus.Finished or AuctionStatus.ReserveNotMet or AuctionStatus.NoBids;
        return new AuctionResultResponse(
            auction.Id,
            auction.ProductName,
            auction.Seller,
            auction.Status,
            isEnded,
            auction.Status == AuctionStatus.Finished,
            auction.Winner,
            auction.WinningAmount,
            auction.ReservePrice,
            auction.BidCount,
            auction.EndTime);
    }
}
