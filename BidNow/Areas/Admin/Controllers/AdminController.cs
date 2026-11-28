using System.Security.Claims;
using BidNow.Models;
using BidNow.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Areas.Admin.Controllers;

// Base de todos los controladores del panel: area "Admin" y solo rol Admin.
// Un usuario sin el rol recibe 403 aunque escriba la URL a mano.
[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public abstract class AdminController : Controller
{
    protected string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Mensaje de exito o error por TempData y vuelta a la accion indicada
    protected IActionResult RedirectWithResult(ServiceResult result, string successMessage, string action,
        object? routeValues = null)
    {
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? successMessage : result.Error;
        return RedirectToAction(action, routeValues);
    }
}
