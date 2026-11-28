using BidNow.ViewModels;

namespace BidNow.Services;

public interface IBidService
{
    // Aplica todas las reglas de negocio de una puja y la guarda de forma segura ante concurrencia
    Task<ServiceResult<BidPlacedResult>> PlaceBidAsync(int auctionId, string userId, long amount);

    // Subastas donde el usuario pujo, con estado calculado (Ganando, Superado, Ganada, Perdida)
    Task<List<MyBidRowViewModel>> GetMyBidsAsync(string userId);
}
