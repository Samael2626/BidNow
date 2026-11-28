namespace BidNow.Services;

// Datos de una puja aceptada. Sirven para el mensaje al usuario y, en tiempo real,
// para avisar a todos los que ven la subasta y al postor que fue superado.
public record BidPlacedResult(
    int AuctionId,
    string AuctionTitle,
    long Amount,
    int BidCount,
    DateTime EndsAt,
    DateTime PlacedAt,
    long MinNextBid,
    string BidderAlias,
    string? PreviousLeaderId,
    bool WasExtended);
