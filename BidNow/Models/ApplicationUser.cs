using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace BidNow.Models;

public class ApplicationUser : IdentityUser
{
    public const int DisplayNameMaxLength = 50;

    [Required]
    [StringLength(DisplayNameMaxLength)]
    public string DisplayName { get; set; } = string.Empty;

    public bool IsBlocked { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Auction> AuctionsSold { get; set; } = new List<Auction>();
    public ICollection<Auction> AuctionsWon { get; set; } = new List<Auction>();
    public ICollection<Bid> Bids { get; set; } = new List<Bid>();
    public ICollection<Rating> RatingsGiven { get; set; } = new List<Rating>();
    public ICollection<Rating> RatingsReceived { get; set; } = new List<Rating>();
}
