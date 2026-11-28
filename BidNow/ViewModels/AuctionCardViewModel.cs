using BidNow.Models;

namespace BidNow.ViewModels;

// Tarjeta del catalogo
public class AuctionCardViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public AuctionStatus Status { get; set; }
    public long CurrentPrice { get; set; }
    public int BidCount { get; set; }
    public DateTime EndsAt { get; set; }
    public string? MainImagePath { get; set; }
}
