using System.ComponentModel.DataAnnotations;
using BidNow.Models;

namespace BidNow.ViewModels;

public class AdminDashboardViewModel
{
    public int ActiveAuctions { get; set; }
    public int BidsToday { get; set; }
    public int Users { get; set; }
    public int BlockedUsers { get; set; }
    public int FinishedWithWinner { get; set; }

    // Suma del precio final de las subastas cerradas o entregadas con ganador
    public long TotalAuctioned { get; set; }
}

public class AdminUserRow
{
    public string Id { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsBlocked { get; set; }
    public bool IsAdmin { get; set; }
    public int AuctionCount { get; set; }
    public int BidCount { get; set; }
}

public class AdminAuctionRow
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SellerName { get; set; } = string.Empty;
    public AuctionStatus Status { get; set; }
    public bool IsHidden { get; set; }
    public long CurrentPrice { get; set; }
    public int BidCount { get; set; }
    public DateTime EndsAt { get; set; }
    public bool CanCancel => Status == AuctionStatus.Active;
}

public class AdminAuctionsViewModel
{
    public const int MaxRows = 200;

    public AuctionStatus? Status { get; set; }
    public string? Q { get; set; }
    public List<AdminAuctionRow> Auctions { get; set; } = new();
}

public record AdminCategoryRow(int Id, string Name, int AuctionCount);

public class CategoryFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(Category.NameMaxLength, MinimumLength = 2,
        ErrorMessage = "El nombre debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Nombre")]
    public string Name { get; set; } = string.Empty;
}
