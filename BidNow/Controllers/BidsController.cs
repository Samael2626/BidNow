using System.Security.Claims;
using BidNow.Hubs;
using BidNow.Services;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BidNow.Controllers;

// Endpoint de pujar. Toda la logica vive en BidService; aqui solo se traduce el resultado
// y, si la puja se acepto, se emite el evento en vivo.
// Funciona de dos formas: formulario normal (redirect + TempData) o fetch desde JS (JSON).
[Authorize]
public class BidsController(IBidService bidService, IAuctionNotifier notifier) : Controller
{
    public const string RateLimitPolicy = "bids";
    public const string AjaxHeader = "X-Requested-With";
    public const string AjaxHeaderValue = "XMLHttpRequest";

    private bool IsAjax => Request.Headers[AjaxHeader] == AjaxHeaderValue;

    [HttpGet]
    public async Task<IActionResult> Mine()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        return View(await bidService.GetMyBidsAsync(userId));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> Place(int id, PlaceBidViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return Reply(id, false, ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await bidService.PlaceBidAsync(id, userId, form.Amount!.Value);

        if (result.ErrorType == ServiceErrorType.NotFound)
        {
            return IsAjax ? NotFound(new { success = false, message = result.Error }) : NotFound();
        }

        if (!result.Succeeded)
        {
            return Reply(id, false, result.Error!);
        }

        // La puja ya esta guardada: ahora se avisa a todos los que miran la subasta
        var bid = result.Value!;
        await notifier.BidPlacedAsync(bid);

        var message = bid.WasExtended
            ? $"¡Puja de {ColombiaFormat.Money(bid.Amount)} registrada! Vas ganando. Como faltaba poco, el cierre se extendió."
            : $"¡Puja de {ColombiaFormat.Money(bid.Amount)} registrada! Vas ganando.";
        return Reply(id, true, message);
    }

    private IActionResult Reply(int id, bool success, string message)
    {
        if (IsAjax)
        {
            return Json(new { success, message });
        }

        TempData[success ? "Success" : "Error"] = message;
        return RedirectToAction("Details", "Auctions", new { id }, fragment: "bid");
    }
}
