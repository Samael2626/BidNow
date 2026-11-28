using BidNow.Services;

namespace BidNow.Hubs;

// Emite eventos de tiempo real. Separado de BidService para que la logica de negocio
// no dependa de SignalR (y se pueda probar sin el).
public interface IAuctionNotifier
{
    Task BidPlacedAsync(BidPlacedResult bid);

    Task AuctionClosedAsync(ClosedAuctionResult closed);
}
