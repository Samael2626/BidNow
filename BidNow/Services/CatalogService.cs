using BidNow.Data;
using BidNow.Hubs;
using BidNow.Models;
using BidNow.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace BidNow.Services;

public class CatalogService(ApplicationDbContext db) : ICatalogService
{
    private const string LikeEscape = "\\";

    // Estados que ve el publico. Draft y Cancelled nunca salen en el catalogo.
    private static readonly AuctionStatus[] FinishedStatuses = [AuctionStatus.Closed, AuctionStatus.Delivered];
    private static readonly AuctionStatus[] PublicStatuses =
        [AuctionStatus.Active, AuctionStatus.Closed, AuctionStatus.Delivered];

    public async Task<CatalogViewModel> SearchAsync(CatalogQuery query)
    {
        var auctions = ApplySort(ApplyFilters(db.Auctions.AsNoTracking(), query), query.Sort);

        var totalCount = await auctions.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)CatalogQuery.PageSize));
        query.Page = Math.Clamp(query.Page, 1, totalPages);

        // Proyeccion directa a ViewModel: SQL solo trae las columnas que la tarjeta necesita
        var cards = await auctions
            .Skip((query.Page - 1) * CatalogQuery.PageSize)
            .Take(CatalogQuery.PageSize)
            .Select(a => new AuctionCardViewModel
            {
                Id = a.Id,
                Title = a.Title,
                CategoryName = a.Category.Name,
                Status = a.Status,
                CurrentPrice = a.CurrentPrice,
                BidCount = a.Bids.Count,
                EndsAt = a.EndsAt,
                MainImagePath = a.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath).FirstOrDefault()
            })
            .ToListAsync();

        var categories = await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOption(c.Id, c.Name))
            .ToListAsync();

        return new CatalogViewModel
        {
            Query = query,
            Auctions = cards,
            Categories = categories,
            TotalCount = totalCount,
            TotalPages = totalPages
        };
    }

    private static IQueryable<Auction> ApplyFilters(IQueryable<Auction> auctions, CatalogQuery query)
    {
        auctions = auctions.Where(a => !a.IsHidden);

        auctions = query.Status switch
        {
            CatalogStatusFilter.Active => auctions.Where(a => a.Status == AuctionStatus.Active),
            CatalogStatusFilter.Finished => auctions.Where(a => FinishedStatuses.Contains(a.Status)),
            _ => auctions.Where(a => PublicStatuses.Contains(a.Status))
        };

        if (query.CategoryId is not null)
        {
            auctions = auctions.Where(a => a.CategoryId == query.CategoryId);
        }

        var term = query.Q?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            term = term.Length > CatalogQuery.MaxSearchLength ? term[..CatalogQuery.MaxSearchLength] : term;
            // LIKE parametrizado; se escapan % y _ para que el usuario busque texto literal
            var pattern = $"%{EscapeLike(term)}%";
            auctions = auctions.Where(a =>
                EF.Functions.Like(a.Title, pattern, LikeEscape) ||
                EF.Functions.Like(a.Description, pattern, LikeEscape));
        }

        return auctions;
    }

    private static IQueryable<Auction> ApplySort(IQueryable<Auction> auctions, CatalogSort sort) => sort switch
    {
        CatalogSort.Newest => auctions.OrderByDescending(a => a.StartsAt).ThenByDescending(a => a.Id),
        CatalogSort.PriceAsc => auctions.OrderBy(a => a.CurrentPrice).ThenBy(a => a.Id),
        CatalogSort.PriceDesc => auctions.OrderByDescending(a => a.CurrentPrice).ThenBy(a => a.Id),
        _ => auctions.OrderBy(a => a.EndsAt).ThenBy(a => a.Id)
    };

    private static string EscapeLike(string value) =>
        value.Replace(LikeEscape, LikeEscape + LikeEscape)
            .Replace("%", LikeEscape + "%")
            .Replace("_", LikeEscape + "_");

    public async Task<AuctionDetailsViewModel?> GetDetailsAsync(int auctionId, string? userId, bool isAdmin)
    {
        var details = await db.Auctions.AsNoTracking()
            .Where(a => a.Id == auctionId)
            .Select(a => new
            {
                a.SellerId,
                Model = new AuctionDetailsViewModel
                {
                    Id = a.Id,
                    Title = a.Title,
                    Description = a.Description,
                    CategoryName = a.Category.Name,
                    Status = a.Status,
                    IsHidden = a.IsHidden,
                    StartingPrice = a.StartingPrice,
                    MinIncrement = a.MinIncrement,
                    CurrentPrice = a.CurrentPrice,
                    BidCount = a.Bids.Count,
                    StartsAt = a.StartsAt,
                    EndsAt = a.EndsAt,
                    ImagePaths = a.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath).ToList(),
                    WinnerAlias = a.Winner == null ? null : a.Winner.DisplayName
                }
            })
            .FirstOrDefaultAsync();

        if (details is null)
        {
            return null;
        }

        var model = details.Model;
        model.IsOwner = userId is not null && details.SellerId == userId;

        // Lo que no es publico solo lo ven su duenio y el admin; para el resto "no existe" (404)
        if (!model.IsPublic && !model.IsOwner && !isAdmin)
        {
            return null;
        }

        model.WinnerAlias = model.WinnerAlias is null ? null : NameMasker.MaskName(model.WinnerAlias);
        model.RecentBids = await GetRecentBidsAsync(auctionId);
        model.IsLeading = userId is not null && await db.Bids
            .Where(b => b.AuctionId == auctionId)
            .OrderByDescending(b => b.Amount)
            .Select(b => b.BidderId)
            .FirstOrDefaultAsync() == userId;
        model.Seller = await GetSellerSummaryAsync(details.SellerId);
        return model;
    }

    public async Task<AuctionLiveState?> GetLiveStateAsync(int auctionId)
    {
        // Mismas reglas de visibilidad que un visitante anonimo
        var details = await GetDetailsAsync(auctionId, userId: null, isAdmin: false);
        if (details is null)
        {
            return null;
        }

        return new AuctionLiveState(
            details.Id,
            details.Status == AuctionStatus.Active,
            details.Status.ToDisplayName(),
            details.Status.ToBadgeClass(),
            details.CurrentPrice,
            ColombiaFormat.Money(details.CurrentPrice),
            details.BidCount,
            details.EndsAt.ToString("o"),
            details.MinNextBid,
            ColombiaFormat.Money(details.MinNextBid),
            details.WinnerAlias,
            details.RecentBids
                .Select(b => new LiveBidItem(b.BidderAlias, ColombiaFormat.Money(b.Amount), ColombiaFormat.Date(b.PlacedAt)))
                .ToList(),
            DateTime.UtcNow.ToString("o"));
    }

    private async Task<List<BidHistoryItemViewModel>> GetRecentBidsAsync(int auctionId)
    {
        var bids = await db.Bids.AsNoTracking()
            .Where(b => b.AuctionId == auctionId)
            .OrderByDescending(b => b.Amount)
            .Take(AuctionDetailsViewModel.BidHistorySize)
            .Select(b => new { b.Bidder.DisplayName, b.Amount, b.PlacedAt })
            .ToListAsync();

        // El enmascarado se hace en memoria: es logica de C# que no se traduce a SQL
        return bids.Select(b => new BidHistoryItemViewModel(NameMasker.MaskName(b.DisplayName), b.Amount, b.PlacedAt))
            .ToList();
    }

    private async Task<SellerSummaryViewModel> GetSellerSummaryAsync(string sellerId)
    {
        var seller = await db.Users.AsNoTracking()
            .Where(u => u.Id == sellerId)
            .Select(u => new SellerSummaryViewModel
            {
                DisplayName = u.DisplayName,
                MemberSince = u.CreatedAt,
                RatingCount = u.RatingsReceived.Count,
                AverageRating = u.RatingsReceived.Average(r => (double?)r.Score)
            })
            .FirstAsync();

        return seller;
    }
}
