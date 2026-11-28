using BidNow.Services;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace BidNow.Areas.Admin.Controllers;

public class CategoriesController(IAdminService adminService) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await adminService.GetCategoriesAsync());
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new CategoryFormViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var category = (await adminService.GetCategoriesAsync()).FirstOrDefault(c => c.Id == id);
        return category is null ? NotFound() : View("Form", new CategoryFormViewModel { Id = category.Id, Name = category.Name });
    }

    // Crear y editar comparten la misma accion: Id null = nueva
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CategoryFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", form);
        }

        var result = await adminService.SaveCategoryAsync(form);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View("Form", form);
        }

        TempData["Success"] = form.Id is null ? "Categoría creada." : "Categoría actualizada.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await adminService.DeleteCategoryAsync(id);
        return RedirectWithResult(result, "Categoría eliminada.", nameof(Index));
    }
}
