using BidNow.Models;

namespace BidNow.Services;

public interface IImageService
{
    // Valida extension, tamano, firma del archivo y cantidad total (existentes + nuevas)
    Task<ServiceResult> ValidateAsync(IReadOnlyCollection<IFormFile> files, int existingCount);

    // Guarda los archivos con nombre GUID y devuelve sus rutas web ("/uploads/...")
    Task<List<string>> SaveAsync(IEnumerable<IFormFile> files);

    // Borra el archivo fisico. Solo toca archivos dentro de /uploads (nunca las imagenes del seed).
    void Delete(string webPath);

    // Mueve una imagen una posicion (-1 izquierda, +1 derecha) y renumera SortOrder 0..n-1
    bool Move(List<AuctionImage> images, int imageId, int offset);
}
