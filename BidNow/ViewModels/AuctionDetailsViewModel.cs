using BidNow.Models;

namespace BidNow.ViewModels;

public class AuctionDetailsViewModel
{
    public const int BidHistorySize = 20;

    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public AuctionStatus Status { get; set; }
    public bool IsHidden { get; set; }

    public long StartingPrice { get; set; }
    public long MinIncrement { get; set; }
    public long CurrentPrice { get; set; }
    public int BidCount { get; set; }

    // Monto minimo de la siguiente puja (regla 1): sin pujas basta el precio inicial
    public long MinNextBid => BidCount == 0 ? StartingPrice : CurrentPrice + MinIncrement;

    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }

    public List<string> ImagePaths { get; set; } = new();
    public List<BidHistoryItemViewModel> RecentBids { get; set; } = new();

    public SellerSummaryViewModel Seller { get; set; } = new();
    public string? WinnerAlias { get; set; }

    // Vista previa del duenio o del admin cuando la subasta no es publica
    public bool IsOwner { get; set; }

    // El usuario actual tiene la puja mas alta
    public bool IsLeading { get; set; }

    // Calificacion y entrega (solo vendedor y ganador, con la subasta ya cerrada)
    public RatingPanelViewModel? RatingPanel { get; set; }

    // Para enlazar al perfil publico del vendedor
    public string SellerId { get; set; } = string.Empty;
    public bool IsPublic => !IsHidden && Status is AuctionStatus.Active or AuctionStatus.Closed or AuctionStatus.Delivered;
    public bool IsFinished => Status is not AuctionStatus.Active and not AuctionStatus.Draft;
}

public record BidHistoryItemViewModel(string BidderAlias, long Amount, DateTime PlacedAt);

public class SellerSummaryViewModel
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTime MemberSince { get; set; }
    public double? AverageRating { get; set; }
    public int RatingCount { get; set; }
}
