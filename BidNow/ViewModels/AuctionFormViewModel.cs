using System.ComponentModel.DataAnnotations;
using BidNow.Models;

namespace BidNow.ViewModels;

// Formulario de crear/editar subasta. Los campos numericos son nullable para que
// [Required] muestre nuestro mensaje en espanol cuando vienen vacios.
public class AuctionFormViewModel
{
    public const long MinPrice = 1_000;
    public const long MaxPrice = 1_000_000_000;

    public int? Id { get; set; }

    [Required(ErrorMessage = "El título es obligatorio.")]
    [StringLength(Auction.TitleMaxLength, MinimumLength = 5,
        ErrorMessage = "El título debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Título")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(Auction.DescriptionMaxLength, MinimumLength = 20,
        ErrorMessage = "La descripción debe tener entre {2} y {1} caracteres.")]
    [Display(Name = "Descripción")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Selecciona una categoría.")]
    [Display(Name = "Categoría")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "El precio inicial es obligatorio.")]
    [Range(MinPrice, MaxPrice, ErrorMessage = "El precio inicial debe estar entre $ 1.000 y $ 1.000.000.000.")]
    [Display(Name = "Precio inicial (COP)")]
    public long? StartingPrice { get; set; }

    [Required(ErrorMessage = "El incremento mínimo es obligatorio.")]
    [Range(1, MaxPrice, ErrorMessage = "El incremento mínimo debe ser mayor que cero.")]
    [Display(Name = "Incremento mínimo (COP)")]
    public long? MinIncrement { get; set; }

    // Hora de Colombia tal como la escribe el usuario; el servicio la convierte a UTC
    [Required(ErrorMessage = "La fecha de cierre es obligatoria.")]
    [DataType(DataType.DateTime)]
    [Display(Name = "Fecha y hora de cierre (hora de Colombia)")]
    public DateTime? EndsAtLocal { get; set; }

    [Display(Name = "Imágenes")]
    public List<IFormFile> NewImages { get; set; } = new();

    // Solo para mostrar (no se bindean desde el formulario)
    public AuctionStatus Status { get; set; } = AuctionStatus.Draft;
    public List<AuctionImageViewModel> ExistingImages { get; set; } = new();
    public List<CategoryOption> Categories { get; set; } = new();
    public int MaxImages { get; set; }
    public int MaxImageMb { get; set; }
}
