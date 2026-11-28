using BidNow.Models;

namespace BidNow.ViewModels;

public class MyAuctionsViewModel
{
    // null = todas
    public AuctionStatus? StatusFilter { get; set; }
    public List<MyAuctionRowViewModel> Auctions { get; set; } = new();
    public Dictionary<AuctionStatus, int> CountByStatus { get; set; } = new();
    public int TotalCount => CountByStatus.Values.Sum();
}

public class MyAuctionRowViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public AuctionStatus Status { get; set; }
    public long CurrentPrice { get; set; }
    public int BidCount { get; set; }
    public DateTime EndsAt { get; set; }
    public string? MainImagePath { get; set; }

    // Acciones permitidas segun estado (el servidor las vuelve a validar al ejecutarlas)
    public bool CanEdit => Status == AuctionStatus.Draft;
    public bool CanPublish => Status == AuctionStatus.Draft;
    public bool CanDelete => Status == AuctionStatus.Draft && BidCount == 0;
    public bool CanCancel => Status == AuctionStatus.Active && BidCount == 0;
}
