using System.Security.Claims;
using BidNow.Services;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BidNow.Controllers;

// Endpoint de pujar. Toda la logica vive en BidService; aqui solo se traduce el resultado.
[Authorize]
public class BidsController(IBidService bidService) : Controller
{
    public const string RateLimitPolicy = "bids";

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> Place(int id, PlaceBidViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToDetails(id);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await bidService.PlaceBidAsync(id, userId, form.Amount!.Value);

        if (result.ErrorType == ServiceErrorType.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return RedirectToDetails(id);
        }

        var bid = result.Value!;
        TempData["Success"] = bid.WasExtended
            ? $"¡Puja de {ColombiaFormat.Money(bid.Amount)} registrada! Vas ganando. Como faltaba poco, el cierre se extendió."
            : $"¡Puja de {ColombiaFormat.Money(bid.Amount)} registrada! Vas ganando.";
        return RedirectToDetails(id);
    }

    private IActionResult RedirectToDetails(int id) =>
        RedirectToAction("Details", "Auctions", new { id }, fragment: "bid");
}
