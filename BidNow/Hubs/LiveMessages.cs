namespace BidNow.Hubs;

// Mensajes que el servidor envia por SignalR. Los montos y fechas van ya formateados
// en es-CO para que el cliente no repita la logica de formato.

public record LiveBidItem(string BidderAlias, string Amount, string PlacedAt);

// A todos los que ven la subasta (grupo "auction-{id}")
public record BidPlacedMessage(
    int AuctionId,
    long Amount,
    string AmountText,
    int BidCount,
    string EndsAtUtc,
    string EndsAtText,
    long MinNextBid,
    string MinNextBidText,
    bool WasExtended,
    LiveBidItem Bid);

// Solo al postor que acaba de ser superado
public record OutbidMessage(int AuctionId, string AuctionTitle, string NewAmountText);

// A todos los que ven la subasta cuando el worker la cierra
public record AuctionClosedMessage(int AuctionId, string? WinnerAlias, string FinalPriceText);

// Solo al ganador
public record AuctionWonMessage(int AuctionId, string AuctionTitle, string FinalPriceText);

// Estado completo al unirse o reconectarse (por si se perdieron eventos mientras no habia conexion)
public record AuctionLiveState(
    int AuctionId,
    bool IsActive,
    string StatusName,
    string StatusBadgeClass,
    long CurrentPrice,
    string CurrentPriceText,
    int BidCount,
    string EndsAtUtc,
    long MinNextBid,
    string MinNextBidText,
    string? WinnerAlias,
    List<LiveBidItem> RecentBids,
    string ServerNowUtc);
