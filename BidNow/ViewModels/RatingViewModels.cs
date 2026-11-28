using System.ComponentModel.DataAnnotations;
using BidNow.Models;

namespace BidNow.ViewModels;

// Panel del detalle que ven el vendedor y el ganador de una subasta cerrada
public class RatingPanelViewModel
{
    public int AuctionId { get; set; }
    public AuctionStatus Status { get; set; }
    public bool IsSeller { get; set; }

    // La otra parte: si soy vendedor, el ganador; si soy ganador, el vendedor
    public string CounterpartId { get; set; } = string.Empty;
    public string CounterpartName { get; set; } = string.Empty;

    public RatingItemViewModel? MyRating { get; set; }
    public RatingItemViewModel? ReceivedRating { get; set; }

    public bool CanRate => MyRating is null;
    public bool CanMarkDelivered => IsSeller && Status == AuctionStatus.Closed;
    public RatingFormViewModel Form { get; set; } = new();
}

public record RatingItemViewModel(string FromName, int Score, string? Comment, DateTime CreatedAt, string? AuctionTitle = null);

public class RatingFormViewModel
{
    [Required(ErrorMessage = "Elige una calificación.")]
    [Range(Rating.MinScore, Rating.MaxScore, ErrorMessage = "La calificación debe ser de 1 a 5.")]
    [Display(Name = "Calificación")]
    public int? Score { get; set; }

    [StringLength(Rating.CommentMaxLength, ErrorMessage = "El comentario puede tener máximo {1} caracteres.")]
    [Display(Name = "Comentario (opcional)")]
    public string? Comment { get; set; }
}

// Perfil publico con la reputacion del usuario
public class UserProfileViewModel
{
    public const int RecentRatingsSize = 10;

    public string UserId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public DateTime MemberSince { get; set; }
    public double? AverageRating { get; set; }
    public int RatingCount { get; set; }
    public int AuctionsSold { get; set; }
    public List<RatingItemViewModel> RecentRatings { get; set; } = new();
}
