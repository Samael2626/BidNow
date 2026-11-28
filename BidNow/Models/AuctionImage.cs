using System.ComponentModel.DataAnnotations;

namespace BidNow.Models;

public class AuctionImage
{
    public const int FilePathMaxLength = 260;

    public int Id { get; set; }

    public int AuctionId { get; set; }
    public Auction Auction { get; set; } = null!;

    // Ruta web relativa, ej. "/uploads/<guid>.jpg"
    [Required]
    [StringLength(FilePathMaxLength)]
    public string FilePath { get; set; } = string.Empty;

    public int SortOrder { get; set; }
}
