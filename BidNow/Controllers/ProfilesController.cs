using BidNow.Services;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Controllers;

// Perfil publico de un usuario con su reputacion
public class ProfilesController(IRatingService ratingService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var profile = await ratingService.GetProfileAsync(id);
        return profile is null ? NotFound() : View(profile);
    }
}
