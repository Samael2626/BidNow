using System.ComponentModel.DataAnnotations;
using BidNow.Services;

namespace BidNow.ViewModels;

public class PlaceBidViewModel
{
    [Required(ErrorMessage = "Escribe el monto de tu puja.")]
    [Range(1, BidService.MaxBidAmount, ErrorMessage = "El monto de la puja no es válido.")]
    [Display(Name = "Tu puja (COP)")]
    public long? Amount { get; set; }
}
