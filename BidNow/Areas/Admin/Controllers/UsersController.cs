using BidNow.Services;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Areas.Admin.Controllers;

public class UsersController(IAdminService adminService) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index(string? q)
    {
        ViewData["Q"] = q;
        return View(await adminService.GetUsersAsync(q));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Block(string id)
    {
        var result = await adminService.SetUserBlockedAsync(id, blocked: true, CurrentUserId);
        return RedirectWithResult(result, "Usuario bloqueado. Sus subastas activas quedaron ocultas.", nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unblock(string id)
    {
        var result = await adminService.SetUserBlockedAsync(id, blocked: false, CurrentUserId);
        return RedirectWithResult(result,
            "Usuario desbloqueado. Sus subastas ocultas siguen ocultas: revísalas en Subastas.", nameof(Index));
    }
}
