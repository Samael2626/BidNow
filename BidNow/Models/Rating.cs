using System.ComponentModel.DataAnnotations;

namespace BidNow.Models;

public class Rating
{
    public const int MinScore = 1;
    public const int MaxScore = 5;
    public const int CommentMaxLength = 500;

    public int Id { get; set; }

    public int AuctionId { get; set; }
    public Auction Auction { get; set; } = null!;

    [Required]
    public string FromUserId { get; set; } = string.Empty;
    public ApplicationUser FromUser { get; set; } = null!;

    [Required]
    public string ToUserId { get; set; } = string.Empty;
    public ApplicationUser ToUser { get; set; } = null!;

    [Range(MinScore, MaxScore)]
    public int Score { get; set; }

    [StringLength(CommentMaxLength)]
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
