using System.ComponentModel.DataAnnotations;

namespace BidNow.Models;

public class Auction
{
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 4000;

    public int Id { get; set; }

    [Required]
    [StringLength(TitleMaxLength)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(DescriptionMaxLength)]
    public string Description { get; set; } = string.Empty;

    // Dinero en pesos colombianos enteros (long): sin decimales, sin errores de redondeo
    public long StartingPrice { get; set; }
    public long MinIncrement { get; set; }
    public long CurrentPrice { get; set; }

    // Siempre en UTC
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }

    public AuctionStatus Status { get; set; } = AuctionStatus.Draft;

    [Required]
    public string SellerId { get; set; } = string.Empty;
    public ApplicationUser Seller { get; set; } = null!;

    public string? WinnerId { get; set; }
    public ApplicationUser? Winner { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public bool IsHidden { get; set; }

    // Token de concurrencia: EF lo incluye en el WHERE del UPDATE.
    // Si otra puja lo cambio antes, el UPDATE afecta 0 filas y EF lanza DbUpdateConcurrencyException.
    [ConcurrencyCheck]
    public int Version { get; set; }

    public ICollection<AuctionImage> Images { get; set; } = new List<AuctionImage>();
    public ICollection<Bid> Bids { get; set; } = new List<Bid>();
    public ICollection<Rating> Ratings { get; set; } = new List<Rating>();
}
