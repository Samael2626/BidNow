using System.ComponentModel.DataAnnotations;

namespace BidNow.Models;

public class Bid
{
    public int Id { get; set; }

    public int AuctionId { get; set; }
    public Auction Auction { get; set; } = null!;

    [Required]
    public string BidderId { get; set; } = string.Empty;
    public ApplicationUser Bidder { get; set; } = null!;

    public long Amount { get; set; }

    public DateTime PlacedAt { get; set; } = DateTime.UtcNow;
}
