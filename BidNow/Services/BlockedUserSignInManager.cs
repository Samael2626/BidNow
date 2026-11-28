using BidNow.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace BidNow.Services;

// SignInManager de Identity con una sola regla extra: un usuario bloqueado no puede iniciar sesion.
// Al sobrescribir CanSignInAsync la regla aplica a cualquier forma de login, no solo al formulario.
public class BlockedUserSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes,
        confirmation)
{
    public override async Task<bool> CanSignInAsync(ApplicationUser user)
    {
        if (user.IsBlocked)
        {
            Logger.LogWarning("Intento de login de usuario bloqueado {UserId}", user.Id);
            return false;
        }

        return await base.CanSignInAsync(user);
    }
}
