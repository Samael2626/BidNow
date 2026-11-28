using BidNow.Models;
using BidNow.Services;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Areas.Admin.Controllers;

// Moderacion de subastas: ocultar/mostrar y cancelar
public class AuctionsController(IAdminService adminService, IAuctionService auctionService) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index(AuctionStatus? status, string? q)
    {
        return View(await adminService.GetAuctionsAsync(status, q));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Hide(int id, AuctionStatus? status, string? q)
    {
        var result = await adminService.SetAuctionHiddenAsync(id, hidden: true);
        return RedirectWithResult(result, "Subasta ocultada.", nameof(Index), new { status, q });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Show(int id, AuctionStatus? status, string? q)
    {
        var result = await adminService.SetAuctionHiddenAsync(id, hidden: false);
        return RedirectWithResult(result, "Subasta visible de nuevo.", nameof(Index), new { status, q });
    }

    // Regla 8: con pujas, solo un Admin puede cancelar. Reutiliza la logica de AuctionService.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, AuctionStatus? status, string? q)
    {
        var result = await auctionService.CancelAsync(id, CurrentUserId, isAdmin: true);
        return RedirectWithResult(result, "Subasta cancelada.", nameof(Index), new { status, q });
    }
}
