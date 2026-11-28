namespace BidNow.Models;

// Ciclo de vida de una subasta: Draft -> Active -> Closed -> Delivered (o Cancelled por Admin)
public enum AuctionStatus
{
    Draft = 0,
    Active = 1,
    Closed = 2,
    Delivered = 3,
    Cancelled = 4
}
