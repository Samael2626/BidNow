using System.Security.Claims;
using BidNow.Services;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Controllers;

[Authorize]
public class RatingsController(IRatingService ratingService) : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int auctionId, RatingFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;
            return RedirectToDetails(auctionId);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result = await ratingService.RateAsync(auctionId, userId, form.Score!.Value, form.Comment);
        switch (result.ErrorType)
        {
            case ServiceErrorType.NotFound:
                return NotFound();
            case ServiceErrorType.Forbidden:
                return Forbid();
        }

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "¡Gracias! Tu calificación quedó registrada." : result.Error;
        return RedirectToDetails(auctionId);
    }

    private IActionResult RedirectToDetails(int auctionId) =>
        RedirectToAction("Details", "Auctions", new { id = auctionId }, fragment: "rating");
}
