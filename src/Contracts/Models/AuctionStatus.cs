namespace Contracts.Models;

public enum AuctionStatus
{
    Scheduled = 0,
    Open = 1,
    Finished = 2,
    ReserveNotMet = 3,
    NoBids = 4
}
