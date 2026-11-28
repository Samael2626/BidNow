using BidNow.Services;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Areas.Admin.Controllers;

public class DashboardController(IAdminService adminService) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await adminService.GetDashboardAsync());
    }
}
