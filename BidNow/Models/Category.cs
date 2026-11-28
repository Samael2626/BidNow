using System.ComponentModel.DataAnnotations;

namespace BidNow.Models;

public class Category
{
    public const int NameMaxLength = 60;

    public int Id { get; set; }

    [Required]
    [StringLength(NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    public ICollection<Auction> Auctions { get; set; } = new List<Auction>();
}
