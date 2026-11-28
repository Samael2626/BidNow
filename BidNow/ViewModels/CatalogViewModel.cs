namespace BidNow.ViewModels;

public class CatalogViewModel
{
    public CatalogQuery Query { get; set; } = new();
    public List<AuctionCardViewModel> Auctions { get; set; } = new();
    public List<CategoryOption> Categories { get; set; } = new();
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
