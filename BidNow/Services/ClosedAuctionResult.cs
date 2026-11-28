namespace BidNow.Services;

// Subasta que el worker acaba de cerrar (WinnerId null = se cerro sin pujas)
public record ClosedAuctionResult(
    int AuctionId,
    string Title,
    string SellerId,
    string? WinnerId,
    string? WinnerAlias,
    long FinalPrice);
