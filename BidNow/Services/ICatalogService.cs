using BidNow.Hubs;
using BidNow.ViewModels;

namespace BidNow.Services;

// Consultas publicas de solo lectura: catalogo y detalle de subasta
public interface ICatalogService
{
    Task<CatalogViewModel> SearchAsync(CatalogQuery query);

    // Devuelve null si la subasta no existe o el usuario no puede verla (no publica y no es suya)
    Task<AuctionDetailsViewModel?> GetDetailsAsync(int auctionId, string? userId, bool isAdmin);

    // Estado actual para el cliente de tiempo real. null si la subasta no es publica.
    Task<AuctionLiveState?> GetLiveStateAsync(int auctionId);
}
