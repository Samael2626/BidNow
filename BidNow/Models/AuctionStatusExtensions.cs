namespace BidNow.Models;

// Textos y colores de cada estado para las vistas
public static class AuctionStatusExtensions
{
    public static string ToDisplayName(this AuctionStatus status) => status switch
    {
        AuctionStatus.Draft => "Borrador",
        AuctionStatus.Active => "Activa",
        AuctionStatus.Closed => "Cerrada",
        AuctionStatus.Delivered => "Entregada",
        AuctionStatus.Cancelled => "Cancelada",
        _ => status.ToString()
    };

    public static string ToBadgeClass(this AuctionStatus status) => status switch
    {
        AuctionStatus.Draft => "text-bg-secondary",
        AuctionStatus.Active => "text-bg-success",
        AuctionStatus.Closed => "text-bg-dark",
        AuctionStatus.Delivered => "text-bg-primary",
        AuctionStatus.Cancelled => "text-bg-danger",
        _ => "text-bg-light"
    };
}
