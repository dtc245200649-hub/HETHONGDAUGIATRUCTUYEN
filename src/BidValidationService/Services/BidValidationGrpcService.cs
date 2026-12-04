using System.Globalization;
using BidValidationService.Data;
using Contracts.Grpc;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;

namespace BidValidationService.Services;

public class BidValidationGrpcService : BidValidationGrpc.BidValidationGrpcBase
{
    private readonly ValidationDbContext _context;
    private readonly ILogger<BidValidationGrpcService> _logger;

    public BidValidationGrpcService(ValidationDbContext context, ILogger<BidValidationGrpcService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public override async Task<ValidateBidResponse> ValidateBid(
        ValidateBidRequest request,
        ServerCallContext context)
    {
        if (!Guid.TryParse(request.AuctionId, out var auctionId))
        {
            return new ValidateBidResponse
            {
                IsValid = false,
                ErrorCode = "INVALID_AUCTION_ID",
                Message = "Invalid auction ID format.",
                MinimumRequiredAmount = "0"
            };
        }

        if (!decimal.TryParse(request.Amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            return new ValidateBidResponse
            {
                IsValid = false,
                ErrorCode = "INVALID_AMOUNT",
                Message = "Invalid bid amount format.",
                MinimumRequiredAmount = "0"
            };
        }

        var auction = await _context.Auctions
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == auctionId, context.CancellationToken);

        var outcome = BidValidationEvaluator.Evaluate(auction, request.Bidder, amount, DateTime.UtcNow);

        _logger.LogInformation(
            "gRPC ValidateBid for Auction={AuctionId}, Bidder={Bidder}, Amount={Amount} -> Valid={IsValid} ({ErrorCode})",
            auctionId, request.Bidder, amount, outcome.IsValid, outcome.ErrorCode);

        return new ValidateBidResponse
        {
            IsValid = outcome.IsValid,
            ErrorCode = outcome.ErrorCode,
            Message = outcome.Message,
            MinimumRequiredAmount = outcome.MinimumRequiredAmount.ToString(CultureInfo.InvariantCulture)
        };
    }
}
