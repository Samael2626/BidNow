using System.ComponentModel.DataAnnotations;
using BidNow.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BidNow.Areas.Identity.Pages.Account;

// Reemplaza el login por defecto: textos en espanol y mensaje claro para usuarios bloqueados.
[AllowAnonymous]
public class LoginModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    ILogger<LoginModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "El correo no es válido.")]
        [Display(Name = "Correo electrónico")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Recordarme")]
        public bool RememberMe { get; set; }
    }

    public async Task OnGetAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl ?? Url.Content("~/");

        // Limpia cualquier cookie externa previa para un login limpio
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl ?? Url.Content("~/");
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await signInManager.PasswordSignInAsync(
            Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);

        if (result.Succeeded)
        {
            logger.LogInformation("Login correcto {Email}", Input.Email);
            return LocalRedirect(ReturnUrl);
        }

        // IsNotAllowed lo produce BlockedUserSignInManager cuando el usuario esta bloqueado
        if (result.IsNotAllowed && await IsBlockedWithValidPasswordAsync(Input.Email, Input.Password))
        {
            ModelState.AddModelError(string.Empty, "Tu cuenta está bloqueada. Contacta al administrador.");
            return Page();
        }

        ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
        return Page();
    }

    // Identity revisa el bloqueo ANTES que la contrasena. Se valida la contrasena aqui
    // para no revelar a un tercero que un correo existe y esta bloqueado.
    private async Task<bool> IsBlockedWithValidPasswordAsync(string email, string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        return user is { IsBlocked: true } && await userManager.CheckPasswordAsync(user, password);
    }
}
