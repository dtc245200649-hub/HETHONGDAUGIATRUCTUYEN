namespace Contracts.Models;

public record ApiError(
    string Code,
    string Message,
    decimal? MinimumRequiredAmount = null);
