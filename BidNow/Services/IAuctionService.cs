using BidNow.Models;
using BidNow.ViewModels;

namespace BidNow.Services;

// Ciclo de vida de una subasta del lado del vendedor (las pujas viven en BidService)
public interface IAuctionService
{
    Task<MyAuctionsViewModel> GetMyAuctionsAsync(string sellerId, AuctionStatus? status);

    Task<AuctionFormViewModel> BuildCreateFormAsync();

    // Rellena las listas de apoyo del formulario (categorias, limites) al volver a mostrarlo
    Task FillFormOptionsAsync(AuctionFormViewModel form);

    Task<ServiceResult<int>> CreateAsync(string sellerId, AuctionFormViewModel form);

    Task<ServiceResult<AuctionFormViewModel>> GetEditFormAsync(int auctionId, string userId);

    Task<ServiceResult> UpdateAsync(int auctionId, string userId, AuctionFormViewModel form);

    Task<ServiceResult> PublishAsync(int auctionId, string userId);

    Task<ServiceResult> CancelAsync(int auctionId, string userId, bool isAdmin);

    Task<ServiceResult> DeleteAsync(int auctionId, string userId);

    // El vendedor confirma que entrego el articulo al ganador (Closed -> Delivered)
    Task<ServiceResult> MarkDeliveredAsync(int auctionId, string userId);

    Task<ServiceResult> DeleteImageAsync(int auctionId, int imageId, string userId);

    Task<ServiceResult> MoveImageAsync(int auctionId, int imageId, int offset, string userId);

    // Regla 7: cierra las subastas activas vencidas y asigna ganador. Idempotente.
    Task<List<ClosedAuctionResult>> CloseExpiredAuctionsAsync(CancellationToken cancellationToken = default);
}
