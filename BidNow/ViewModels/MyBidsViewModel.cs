using BidNow.Models;

namespace BidNow.ViewModels;

// Estado de "mis pujas" calculado a partir de la subasta y de quien tiene la puja mayor
public enum MyBidState
{
    Winning,
    Outbid,
    Won,
    Lost,
    Cancelled
}

public static class MyBidStateExtensions
{
    public static string ToDisplayName(this MyBidState state) => state switch
    {
        MyBidState.Winning => "Ganando",
        MyBidState.Outbid => "Superado",
        MyBidState.Won => "Ganada",
        MyBidState.Lost => "Perdida",
        _ => "Cancelada"
    };

    public static string ToBadgeClass(this MyBidState state) => state switch
    {
        MyBidState.Winning => "text-bg-success",
        MyBidState.Outbid => "text-bg-warning",
        MyBidState.Won => "text-bg-primary",
        MyBidState.Lost => "text-bg-secondary",
        _ => "text-bg-danger"
    };
}

public class MyBidRowViewModel
{
    public int AuctionId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? MainImagePath { get; set; }
    public AuctionStatus Status { get; set; }
    public bool IsHidden { get; set; }
    public long MyMaxBid { get; set; }
    public long CurrentPrice { get; set; }
    public DateTime EndsAt { get; set; }
    public MyBidState State { get; set; }
    public bool IsActive => Status == AuctionStatus.Active;
}
