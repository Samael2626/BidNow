using BidNow.Data;
using BidNow.Models;
using BidNow.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BidNow.Services;

public class AuctionService(
    ApplicationDbContext db,
    IImageService imageService,
    IOptions<AuctionOptions> options,
    ILogger<AuctionService> logger) : IAuctionService
{
    private const int DefaultDurationDays = 7;

    private readonly AuctionOptions _options = options.Value;

    // ---------- Consultas ----------

    public async Task<MyAuctionsViewModel> GetMyAuctionsAsync(string sellerId, AuctionStatus? status)
    {
        var mine = db.Auctions.AsNoTracking().Where(a => a.SellerId == sellerId);

        var counts = await mine
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        var filtered = status is null ? mine : mine.Where(a => a.Status == status);

        var rows = await filtered
            .OrderByDescending(a => a.Id)
            .Select(a => new MyAuctionRowViewModel
            {
                Id = a.Id,
                Title = a.Title,
                CategoryName = a.Category.Name,
                Status = a.Status,
                CurrentPrice = a.CurrentPrice,
                BidCount = a.Bids.Count,
                EndsAt = a.EndsAt,
                MainImagePath = a.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath).FirstOrDefault()
            })
            .ToListAsync();

        return new MyAuctionsViewModel { StatusFilter = status, Auctions = rows, CountByStatus = counts };
    }

    public async Task<AuctionFormViewModel> BuildCreateFormAsync()
    {
        var localNow = ColombiaFormat.ToLocal(DateTime.UtcNow);
        var form = new AuctionFormViewModel
        {
            MinIncrement = _options.MinIncrementDefault,
            // Por defecto: dentro de 7 dias a la hora en punto
            EndsAtLocal = localNow.Date.AddDays(DefaultDurationDays).AddHours(localNow.Hour)
        };

        await FillFormOptionsAsync(form);
        return form;
    }

    public async Task FillFormOptionsAsync(AuctionFormViewModel form)
    {
        form.Categories = await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryOption(c.Id, c.Name))
            .ToListAsync();
        form.MaxImages = _options.MaxImages;
        form.MaxImageMb = _options.MaxImageMb;
    }

    public async Task<ServiceResult<AuctionFormViewModel>> GetEditFormAsync(int auctionId, string userId)
    {
        var loaded = await LoadOwnedAsync(auctionId, userId, includeImages: true);
        if (!loaded.Succeeded)
        {
            return ServiceResult<AuctionFormViewModel>.From(loaded);
        }

        var auction = loaded.Value!;
        var form = new AuctionFormViewModel
        {
            Id = auction.Id,
            Title = auction.Title,
            Description = auction.Description,
            CategoryId = auction.CategoryId,
            StartingPrice = auction.StartingPrice,
            MinIncrement = auction.MinIncrement,
            EndsAtLocal = ColombiaFormat.ToLocal(auction.EndsAt),
            Status = auction.Status,
            ExistingImages = auction.Images
                .OrderBy(i => i.SortOrder)
                .Select(i => new AuctionImageViewModel(i.Id, i.FilePath, i.SortOrder))
                .ToList()
        };

        await FillFormOptionsAsync(form);
        return ServiceResult<AuctionFormViewModel>.Ok(form);
    }

    // ---------- Crear y editar (solo Draft) ----------

    public async Task<ServiceResult<int>> CreateAsync(string sellerId, AuctionFormViewModel form)
    {
        var validation = await ValidateFormAsync(form, existingImageCount: 0);
        if (!validation.Succeeded)
        {
            return ServiceResult<int>.From(validation);
        }

        var auction = new Auction
        {
            SellerId = sellerId,
            Status = AuctionStatus.Draft,
            StartsAt = DateTime.UtcNow
        };
        ApplyForm(auction, form);

        var savedPaths = await imageService.SaveAsync(form.NewImages);
        AddImages(auction, savedPaths, firstSortOrder: 0);
        db.Auctions.Add(auction);

        var saved = await SaveOrRollbackFilesAsync(savedPaths);
        if (!saved.Succeeded)
        {
            return ServiceResult<int>.From(saved);
        }

        logger.LogInformation("Subasta {AuctionId} creada por {UserId}", auction.Id, sellerId);
        return ServiceResult<int>.Ok(auction.Id);
    }

    public async Task<ServiceResult> UpdateAsync(int auctionId, string userId, AuctionFormViewModel form)
    {
        var loaded = await LoadEditableDraftAsync(auctionId, userId);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        var auction = loaded.Value!;
        var validation = await ValidateFormAsync(form, auction.Images.Count);
        if (!validation.Succeeded)
        {
            return validation;
        }

        ApplyForm(auction, form);
        var nextSortOrder = auction.Images.Count == 0 ? 0 : auction.Images.Max(i => i.SortOrder) + 1;
        var savedPaths = await imageService.SaveAsync(form.NewImages);
        AddImages(auction, savedPaths, nextSortOrder);
        auction.Version++;

        return await SaveOrRollbackFilesAsync(savedPaths);
    }

    // ---------- Cambios de estado ----------

    public async Task<ServiceResult> PublishAsync(int auctionId, string userId)
    {
        var loaded = await LoadOwnedAsync(auctionId, userId, includeImages: false);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        var auction = loaded.Value!;
        if (auction.Status != AuctionStatus.Draft)
        {
            return ServiceResult.Fail("Solo se pueden publicar subastas en borrador.");
        }

        // La subasta arranca en el momento de publicar; la duracion se mide desde ahora
        var now = DateTime.UtcNow;
        if (auction.EndsAt <= now)
        {
            return ServiceResult.Fail("La fecha de cierre ya pasó. Edita la subasta y elige una fecha futura.");
        }

        if (auction.EndsAt - now < TimeSpan.FromHours(_options.MinDurationHours))
        {
            return ServiceResult.Fail(
                $"La subasta debe durar al menos {_options.MinDurationHours} hora(s) desde que se publica.");
        }

        auction.StartsAt = now;
        auction.CurrentPrice = auction.StartingPrice;
        auction.Status = AuctionStatus.Active;
        auction.Version++;

        var result = await SaveWithConcurrencyAsync();
        if (result.Succeeded)
        {
            logger.LogInformation("Subasta {AuctionId} publicada", auctionId);
        }

        return result;
    }

    public async Task<ServiceResult> CancelAsync(int auctionId, string userId, bool isAdmin)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.Id == auctionId);
        if (auction is null)
        {
            return ServiceResult.NotFound();
        }

        if (!isAdmin && auction.SellerId != userId)
        {
            return ServiceResult.Forbidden();
        }

        if (auction.Status != AuctionStatus.Active)
        {
            return ServiceResult.Fail("Solo se pueden cancelar subastas activas. Un borrador se elimina.");
        }

        // Regla 8: con pujas, solo un Admin puede cancelar
        var hasBids = await db.Bids.AnyAsync(b => b.AuctionId == auctionId);
        if (hasBids && !isAdmin)
        {
            return ServiceResult.Fail("La subasta ya tiene pujas: solo un administrador puede cancelarla.");
        }

        auction.Status = AuctionStatus.Cancelled;
        // Subir Version hace que una puja que estaba en vuelo falle por concurrencia
        auction.Version++;

        var result = await SaveWithConcurrencyAsync();
        if (result.Succeeded)
        {
            logger.LogInformation("Subasta {AuctionId} cancelada por {UserId} (admin: {IsAdmin})",
                auctionId, userId, isAdmin);
        }

        return result;
    }

    public async Task<ServiceResult> DeleteAsync(int auctionId, string userId)
    {
        var loaded = await LoadEditableDraftAsync(auctionId, userId);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        var auction = loaded.Value!;
        if (await db.Bids.AnyAsync(b => b.AuctionId == auctionId))
        {
            return ServiceResult.Fail("Una subasta con pujas no se puede eliminar.");
        }

        var imagePaths = auction.Images.Select(i => i.FilePath).ToList();
        db.Auctions.Remove(auction);

        var result = await SaveWithConcurrencyAsync();
        if (result.Succeeded)
        {
            // Los archivos se borran solo despues de confirmar el borrado en base de datos
            imagePaths.ForEach(imageService.Delete);
            logger.LogInformation("Subasta {AuctionId} eliminada", auctionId);
        }

        return result;
    }

    public async Task<ServiceResult> MarkDeliveredAsync(int auctionId, string userId)
    {
        var loaded = await LoadOwnedAsync(auctionId, userId, includeImages: false);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        var auction = loaded.Value!;
        if (auction.Status != AuctionStatus.Closed || auction.WinnerId is null)
        {
            return ServiceResult.Fail("Solo se marca como entregada una subasta cerrada con ganador.");
        }

        auction.Status = AuctionStatus.Delivered;
        auction.Version++;

        var result = await SaveWithConcurrencyAsync();
        if (result.Succeeded)
        {
            logger.LogInformation("Subasta {AuctionId} marcada como entregada", auctionId);
        }

        return result;
    }

    // ---------- Imagenes ----------

    public async Task<ServiceResult> DeleteImageAsync(int auctionId, int imageId, string userId)
    {
        var loaded = await LoadEditableDraftAsync(auctionId, userId);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        var auction = loaded.Value!;
        var image = auction.Images.FirstOrDefault(i => i.Id == imageId);
        if (image is null)
        {
            return ServiceResult.Fail("La imagen no existe.");
        }

        auction.Images.Remove(image);
        db.AuctionImages.Remove(image);
        var ordered = auction.Images.OrderBy(i => i.SortOrder).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].SortOrder = i;
        }

        var result = await SaveWithConcurrencyAsync();
        if (result.Succeeded)
        {
            imageService.Delete(image.FilePath);
        }

        return result;
    }

    public async Task<ServiceResult> MoveImageAsync(int auctionId, int imageId, int offset, string userId)
    {
        var loaded = await LoadEditableDraftAsync(auctionId, userId);
        if (!loaded.Succeeded)
        {
            return loaded;
        }

        if (!imageService.Move(loaded.Value!.Images.ToList(), imageId, offset))
        {
            return ServiceResult.Fail("No se puede mover la imagen en esa dirección.");
        }

        return await SaveWithConcurrencyAsync();
    }

    // ---------- Cierre automatico (lo llama AuctionCloserWorker) ----------

    public async Task<List<ClosedAuctionResult>> CloseExpiredAuctionsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expiredIds = await db.Auctions.AsNoTracking()
            .Where(a => a.Status == AuctionStatus.Active && a.EndsAt <= now)
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);

        var closed = new List<ClosedAuctionResult>();
        foreach (var auctionId in expiredIds)
        {
            var result = await TryCloseAsync(auctionId, now, cancellationToken);
            if (result is not null)
            {
                closed.Add(result);
            }
        }

        return closed;
    }

    // Cierra una subasta. Devuelve null si ya no habia que cerrarla (idempotencia) o si una
    // puja de ultimo segundo la cambio mientras tanto: en ese caso el siguiente ciclo la revisa.
    private async Task<ClosedAuctionResult?> TryCloseAsync(int auctionId, DateTime now, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.Id == auctionId, cancellationToken);

        // Se vuelve a comprobar con el dato fresco: otro ciclo pudo cerrarla, o el
        // anti-sniping pudo extender EndsAt despues de la consulta inicial
        if (auction is null || auction.Status != AuctionStatus.Active || auction.EndsAt > now)
        {
            return null;
        }

        var winner = await db.Bids.AsNoTracking()
            .Where(b => b.AuctionId == auctionId)
            .OrderByDescending(b => b.Amount)
            .Select(b => new { b.BidderId, b.Bidder.DisplayName })
            .FirstOrDefaultAsync(cancellationToken);

        auction.Status = AuctionStatus.Closed;
        auction.WinnerId = winner?.BidderId;
        // Subir Version hace fallar cualquier puja que haya leido la subasta antes del cierre
        auction.Version++;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogWarning("Cierre de la subasta {AuctionId} pospuesto: entro una puja al mismo tiempo", auctionId);
            return null;
        }

        logger.LogInformation("Subasta {AuctionId} cerrada. Ganador: {WinnerId}. Precio final: {FinalPrice}",
            auctionId, winner?.BidderId ?? "sin pujas", auction.CurrentPrice);

        return new ClosedAuctionResult(
            auction.Id,
            auction.Title,
            auction.SellerId,
            winner?.BidderId,
            winner is null ? null : NameMasker.MaskName(winner.DisplayName),
            auction.CurrentPrice);
    }

    // ---------- Apoyo ----------

    // Carga la subasta y verifica en el servidor que pertenece al usuario
    private async Task<ServiceResult<Auction>> LoadOwnedAsync(int auctionId, string userId, bool includeImages)
    {
        var query = db.Auctions.AsQueryable();
        if (includeImages)
        {
            query = query.Include(a => a.Images);
        }

        var auction = await query.FirstOrDefaultAsync(a => a.Id == auctionId);
        if (auction is null)
        {
            return ServiceResult<Auction>.From(ServiceResult.NotFound());
        }

        if (auction.SellerId != userId)
        {
            logger.LogWarning("Usuario {UserId} intento modificar la subasta ajena {AuctionId}", userId, auctionId);
            return ServiceResult<Auction>.From(ServiceResult.Forbidden());
        }

        return ServiceResult<Auction>.Ok(auction);
    }

    private async Task<ServiceResult<Auction>> LoadEditableDraftAsync(int auctionId, string userId)
    {
        var loaded = await LoadOwnedAsync(auctionId, userId, includeImages: true);
        if (loaded.Succeeded && loaded.Value!.Status != AuctionStatus.Draft)
        {
            return ServiceResult<Auction>.From(
                ServiceResult.Fail("Solo se pueden modificar subastas en borrador."));
        }

        return loaded;
    }

    // Validacion de servidor: repite lo de DataAnnotations y agrega reglas que dependen de datos
    private async Task<ServiceResult> ValidateFormAsync(AuctionFormViewModel form, int existingImageCount)
    {
        if (string.IsNullOrWhiteSpace(form.Title) || string.IsNullOrWhiteSpace(form.Description))
        {
            return ServiceResult.Fail("El título y la descripción son obligatorios.");
        }

        if (form.StartingPrice is not (>= AuctionFormViewModel.MinPrice and <= AuctionFormViewModel.MaxPrice))
        {
            return ServiceResult.Fail("El precio inicial no es válido.");
        }

        if (form.MinIncrement is not (> 0 and <= AuctionFormViewModel.MaxPrice))
        {
            return ServiceResult.Fail("El incremento mínimo debe ser mayor que cero.");
        }

        if (form.EndsAtLocal is null || ColombiaFormat.ToUtc(form.EndsAtLocal.Value) <= DateTime.UtcNow)
        {
            return ServiceResult.Fail("La fecha de cierre debe estar en el futuro.");
        }

        if (form.CategoryId is null || !await db.Categories.AnyAsync(c => c.Id == form.CategoryId))
        {
            return ServiceResult.Fail("La categoría seleccionada no existe.");
        }

        return await imageService.ValidateAsync(form.NewImages, existingImageCount);
    }

    private static void ApplyForm(Auction auction, AuctionFormViewModel form)
    {
        auction.Title = form.Title.Trim();
        auction.Description = form.Description.Trim();
        auction.CategoryId = form.CategoryId!.Value;
        auction.StartingPrice = form.StartingPrice!.Value;
        auction.MinIncrement = form.MinIncrement!.Value;
        // En borrador no hay pujas, asi que el precio actual es el inicial
        auction.CurrentPrice = auction.StartingPrice;
        auction.EndsAt = ColombiaFormat.ToUtc(TruncateSeconds(form.EndsAtLocal!.Value));
    }

    private static DateTime TruncateSeconds(DateTime value) =>
        new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);

    private static void AddImages(Auction auction, List<string> paths, int firstSortOrder)
    {
        for (var i = 0; i < paths.Count; i++)
        {
            auction.Images.Add(new AuctionImage { FilePath = paths[i], SortOrder = firstSortOrder + i });
        }
    }

    // Si la base de datos falla, se borran los archivos recien subidos para no dejar basura en disco
    private async Task<ServiceResult> SaveOrRollbackFilesAsync(List<string> savedPaths)
    {
        try
        {
            var result = await SaveWithConcurrencyAsync();
            if (!result.Succeeded)
            {
                savedPaths.ForEach(imageService.Delete);
            }

            return result;
        }
        catch (DbUpdateException)
        {
            savedPaths.ForEach(imageService.Delete);
            throw;
        }
    }

    private async Task<ServiceResult> SaveWithConcurrencyAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return ServiceResult.Ok();
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Conflicto de concurrencia al guardar una subasta");
            return ServiceResult.Conflict("La subasta cambió mientras la editabas. Recarga la página e intenta de nuevo.");
        }
    }
}
