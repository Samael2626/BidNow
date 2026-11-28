using BidNow.ViewModels;

namespace BidNow.Services;

// Regla 9: tras cerrar con ganador, vendedor y ganador se califican una sola vez cada uno
public interface IRatingService
{
    // null si el usuario no es vendedor ni ganador, o si la subasta no cerro con ganador
    Task<RatingPanelViewModel?> GetPanelAsync(int auctionId, string userId);

    Task<ServiceResult> RateAsync(int auctionId, string fromUserId, int score, string? comment);

    Task<UserProfileViewModel?> GetProfileAsync(string userId);
}
