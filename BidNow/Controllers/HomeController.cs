using System.Diagnostics;
using BidNow.Services;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Controllers;

public class HomeController(ICatalogService catalogService) : Controller
{
    // La pagina de inicio es el catalogo publico
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] CatalogQuery query)
    {
        return View(await catalogService.SearchAsync(query));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    // Paginas de error amigables. UseStatusCodePagesWithReExecute envia aqui los 404,
    // y la cookie de Identity envia aqui los 403 (AccessDeniedPath).
    [Route("Home/HttpStatus/{code:int}")]
    public IActionResult HttpStatus(int code)
    {
        Response.StatusCode = code;
        return code switch
        {
            StatusCodes.Status404NotFound => View("NotFound"),
            StatusCodes.Status403Forbidden => View("Forbidden"),
            _ => View("Error", new ErrorViewModel { RequestId = HttpContext.TraceIdentifier })
        };
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
