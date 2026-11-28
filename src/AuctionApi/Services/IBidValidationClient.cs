namespace AuctionApi.Services;

public record BidValidationResult(
    bool IsValid,
    string ErrorCode,
    string Message,
    decimal MinimumRequiredAmount);

public interface IBidValidationClient
{
    Task<BidValidationResult> ValidateBidAsync(
        Guid auctionId,
        string bidder,
        decimal amount,
        CancellationToken cancellationToken = default);
}
