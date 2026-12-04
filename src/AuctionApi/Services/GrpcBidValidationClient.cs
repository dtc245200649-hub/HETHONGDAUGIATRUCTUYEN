using System.Globalization;
using Contracts.Grpc;
using Grpc.Core;

namespace AuctionApi.Services;

public class GrpcBidValidationClient : IBidValidationClient
{
    private readonly BidValidationGrpc.BidValidationGrpcClient _client;
    private readonly IConfiguration _configuration;
    private readonly ILogger<GrpcBidValidationClient> _logger;

    public GrpcBidValidationClient(
        BidValidationGrpc.BidValidationGrpcClient client,
        IConfiguration configuration,
        ILogger<GrpcBidValidationClient> logger)
    {
        _client = client;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<BidValidationResult> ValidateBidAsync(
        Guid auctionId,
        string bidder,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        var timeoutSeconds = _configuration.GetValue("GrpcSettings:TimeoutSeconds", 5);
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds > 0 ? timeoutSeconds : 5);

        _logger.LogInformation(
            "Calling BidValidationService via gRPC for auction {AuctionId} (deadline={TimeoutSeconds}s)",
            auctionId, timeoutSeconds);

        try
        {
            var response = await _client.ValidateBidAsync(new ValidateBidRequest
            {
                AuctionId = auctionId.ToString(),
                Bidder = bidder,
                Amount = amount.ToString(CultureInfo.InvariantCulture)
            }, deadline: deadline, cancellationToken: cancellationToken);

            decimal.TryParse(
                response.MinimumRequiredAmount,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var minRequired);

            return new BidValidationResult(
                response.IsValid,
                response.ErrorCode,
                response.Message,
                minRequired);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
        {
            _logger.LogWarning(ex, "gRPC ValidateBid timed out for auction {AuctionId}", auctionId);
            return new BidValidationResult(
                false,
                "VALIDATION_TIMEOUT",
                "Bid validation service timed out. Please try again.",
                0m);
        }
        catch (RpcException ex)
        {
            _logger.LogError(ex, "gRPC ValidateBid failed with status {StatusCode} for auction {AuctionId}",
                ex.StatusCode, auctionId);
            return new BidValidationResult(
                false,
                "VALIDATION_SERVICE_UNAVAILABLE",
                "Bid validation service is temporarily unavailable.",
                0m);
        }
    }
}
