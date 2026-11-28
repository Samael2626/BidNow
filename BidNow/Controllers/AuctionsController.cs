using System.Security.Claims;
using BidNow.Models;
using BidNow.Services;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Controllers;

// Gestion de subastas del vendedor. Controlador delgado: valida el formulario,
// llama al servicio y traduce el resultado a vista, redirect, 404 o 403.
[Authorize]
public class AuctionsController(
    IAuctionService auctionService,
    ICatalogService catalogService,
    IRatingService ratingService) : Controller
{
    // 5 imagenes de 3 MB mas el resto del formulario, con margen
    private const long MaxUploadRequestBytes = 20 * 1024 * 1024;

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Detalle publico: lo ve cualquiera, incluso sin sesion
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var details = await catalogService.GetDetailsAsync(id, userId, User.IsInRole(AppRoles.Admin));
        if (details is null)
        {
            return NotFound();
        }

        // Panel de calificacion y entrega: solo para vendedor y ganador de una subasta cerrada
        if (userId is not null && details.IsFinished)
        {
            details.RatingPanel = await ratingService.GetPanelAsync(id, userId);
        }

        return View(details);
    }

    [HttpGet]
    public async Task<IActionResult> MyAuctions(AuctionStatus? status)
    {
        return View(await auctionService.GetMyAuctionsAsync(CurrentUserId, status));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View(await auctionService.BuildCreateFormAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    public async Task<IActionResult> Create(AuctionFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            await auctionService.FillFormOptionsAsync(form);
            return View(form);
        }

        var result = await auctionService.CreateAsync(CurrentUserId, form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await auctionService.FillFormOptionsAsync(form);
            return View(form);
        }

        TempData["Success"] = "Subasta creada como borrador. Revisa los datos y publícala cuando quieras.";
        return RedirectToAction(nameof(Edit), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var result = await auctionService.GetEditFormAsync(id, CurrentUserId);
        if (!result.Succeeded)
        {
            return ToErrorResponse(result);
        }

        return View(result.Value);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    public async Task<IActionResult> Edit(int id, AuctionFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayEditAsync(id, form);
        }

        var result = await auctionService.UpdateAsync(id, CurrentUserId, form);
        if (result.ErrorType is ServiceErrorType.NotFound or ServiceErrorType.Forbidden)
        {
            return ToErrorResponse(result);
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return await RedisplayEditAsync(id, form);
        }

        TempData["Success"] = "Cambios guardados.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        var result = await auctionService.PublishAsync(id, CurrentUserId);
        return RedirectWithMessage(result, "¡Subasta publicada! Ya está activa y recibiendo pujas.",
            result.Succeeded ? nameof(MyAuctions) : nameof(Edit), id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await auctionService.CancelAsync(id, CurrentUserId, User.IsInRole(AppRoles.Admin));
        return RedirectWithMessage(result, "Subasta cancelada.", nameof(MyAuctions), id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkDelivered(int id)
    {
        var result = await auctionService.MarkDeliveredAsync(id, CurrentUserId);
        if (result.ErrorType is ServiceErrorType.NotFound or ServiceErrorType.Forbidden)
        {
            return ToErrorResponse(result);
        }

        TempData[result.Succeeded ? "Success" : "Error"] =
            result.Succeeded ? "Marcaste la subasta como entregada." : result.Error;
        return RedirectToAction(nameof(Details), null, new { id }, "rating");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await auctionService.DeleteAsync(id, CurrentUserId);
        return RedirectWithMessage(result, "Subasta eliminada.", nameof(MyAuctions), id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int id, int imageId)
    {
        var result = await auctionService.DeleteImageAsync(id, imageId, CurrentUserId);
        return RedirectWithMessage(result, "Imagen eliminada.", nameof(Edit), id);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveImage(int id, int imageId, int offset)
    {
        var result = await auctionService.MoveImageAsync(id, imageId, offset, CurrentUserId);
        return RedirectWithMessage(result, "Orden de imágenes actualizado.", nameof(Edit), id);
    }

    // Al volver a mostrar Edit con errores se recargan las imagenes y el estado desde la base
    private async Task<IActionResult> RedisplayEditAsync(int id, AuctionFormViewModel form)
    {
        var current = await auctionService.GetEditFormAsync(id, CurrentUserId);
        if (!current.Succeeded)
        {
            return ToErrorResponse(current);
        }

        // Si ya no es borrador la vista no muestra el formulario: el error va por TempData
        if (current.Value!.Status != AuctionStatus.Draft)
        {
            TempData["Error"] = "Solo se pueden modificar subastas en borrador.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        form.Id = id;
        form.Status = current.Value.Status;
        form.ExistingImages = current.Value.ExistingImages;
        await auctionService.FillFormOptionsAsync(form);
        return View(nameof(Edit), form);
    }

    private IActionResult RedirectWithMessage(ServiceResult result, string successMessage, string action, int id)
    {
        if (result.ErrorType is ServiceErrorType.NotFound or ServiceErrorType.Forbidden)
        {
            return ToErrorResponse(result);
        }

        if (result.Succeeded)
        {
            TempData["Success"] = successMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return action == nameof(MyAuctions)
            ? RedirectToAction(nameof(MyAuctions))
            : RedirectToAction(action, new { id });
    }

    private IActionResult ToErrorResponse(ServiceResult result) => result.ErrorType switch
    {
        ServiceErrorType.NotFound => NotFound(),
        ServiceErrorType.Forbidden => Forbid(),
        _ => RedirectToAction(nameof(MyAuctions))
    };
}
