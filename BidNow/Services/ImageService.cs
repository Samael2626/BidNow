using BidNow.Models;
using Microsoft.Extensions.Options;

namespace BidNow.Services;

public class ImageService(
    IWebHostEnvironment environment,
    IOptions<AuctionOptions> options,
    ILogger<ImageService> logger) : IImageService
{
    private const string UploadFolder = "uploads";
    private const string UploadWebPrefix = "/" + UploadFolder + "/";
    private const int BytesPerMb = 1024 * 1024;
    private const int SignatureLength = 12;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly AuctionOptions _options = options.Value;

    public async Task<ServiceResult> ValidateAsync(IReadOnlyCollection<IFormFile> files, int existingCount)
    {
        if (existingCount + files.Count > _options.MaxImages)
        {
            return ServiceResult.Fail($"Máximo {_options.MaxImages} imágenes por subasta.");
        }

        foreach (var file in files)
        {
            var error = await ValidateFileAsync(file);
            if (error is not null)
            {
                return ServiceResult.Fail(error);
            }
        }

        return ServiceResult.Ok();
    }

    private async Task<string?> ValidateFileAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName);
        if (!AllowedExtensions.Contains(extension))
        {
            return $"\"{file.FileName}\" no es una imagen permitida (solo JPG, PNG o WEBP).";
        }

        if (file.Length == 0)
        {
            return $"\"{file.FileName}\" está vacío.";
        }

        if (file.Length > (long)_options.MaxImageMb * BytesPerMb)
        {
            return $"\"{file.FileName}\" pesa más de {_options.MaxImageMb} MB.";
        }

        // La extension se puede falsificar renombrando el archivo: se revisan los primeros bytes
        if (!await HasImageSignatureAsync(file))
        {
            return $"\"{file.FileName}\" no es una imagen válida.";
        }

        return null;
    }

    private static async Task<bool> HasImageSignatureAsync(IFormFile file)
    {
        var header = new byte[SignatureLength];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(header, SignatureLength, throwOnEndOfStream: false);
        if (read < 4)
        {
            return false;
        }

        var isJpeg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        var isPng = header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
        var isWebp = read >= SignatureLength
                     && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                     && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';

        return isJpeg || isPng || isWebp;
    }

    public async Task<List<string>> SaveAsync(IEnumerable<IFormFile> files)
    {
        var folder = Path.Combine(environment.WebRootPath, UploadFolder);
        Directory.CreateDirectory(folder);

        var savedPaths = new List<string>();
        foreach (var file in files)
        {
            // Nunca se usa el nombre original: evita choques y rutas maliciosas ("../../")
            var fileName = $"{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
            await using var output = File.Create(Path.Combine(folder, fileName));
            await file.CopyToAsync(output);
            savedPaths.Add(UploadWebPrefix + fileName);
        }

        return savedPaths;
    }

    public void Delete(string webPath)
    {
        if (!webPath.StartsWith(UploadWebPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // GetFileName descarta cualquier carpeta que venga en la ruta
        var fullPath = Path.Combine(environment.WebRootPath, UploadFolder, Path.GetFileName(webPath));
        try
        {
            File.Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No se rompe la operacion de negocio si el archivo no se pudo borrar
            logger.LogWarning(ex, "No se pudo borrar la imagen {Path}", fullPath);
        }
    }

    public bool Move(List<AuctionImage> images, int imageId, int offset)
    {
        var ordered = images.OrderBy(i => i.SortOrder).ToList();
        var index = ordered.FindIndex(i => i.Id == imageId);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= ordered.Count)
        {
            return false;
        }

        (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        Renumber(ordered);
        return true;
    }

    private static void Renumber(List<AuctionImage> ordered)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
        }
    }
}
