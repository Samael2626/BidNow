using BidNow.Data;
using BidNow.Models;
using BidNow.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BidNow.Services;

public class AdminService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    ILogger<AdminService> logger) : IAdminService
{
    private const int MaxUserRows = 200;

    private static readonly AuctionStatus[] FinishedStatuses = [AuctionStatus.Closed, AuctionStatus.Delivered];

    // ---------- Tablero ----------

    public async Task<AdminDashboardViewModel> GetDashboardAsync()
    {
        var startOfToday = ColombiaFormat.StartOfTodayUtc();
        var finishedWithWinner = db.Auctions.AsNoTracking()
            .Where(a => FinishedStatuses.Contains(a.Status) && a.WinnerId != null);

        return new AdminDashboardViewModel
        {
            ActiveAuctions = await db.Auctions.CountAsync(a => a.Status == AuctionStatus.Active),
            BidsToday = await db.Bids.CountAsync(b => b.PlacedAt >= startOfToday),
            Users = await db.Users.CountAsync(),
            BlockedUsers = await db.Users.CountAsync(u => u.IsBlocked),
            FinishedWithWinner = await finishedWithWinner.CountAsync(),
            // SUM de una consulta vacia es NULL en SQL: se pide long? y se cambia por 0
            TotalAuctioned = await finishedWithWinner.SumAsync(a => (long?)a.CurrentPrice) ?? 0
        };
    }

    // ---------- Usuarios ----------

    public async Task<List<AdminUserRow>> GetUsersAsync(string? search)
    {
        var adminRoleId = await db.Roles.Where(r => r.Name == AppRoles.Admin).Select(r => r.Id).FirstOrDefaultAsync();
        var users = db.Users.AsNoTracking();

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var pattern = SqlLike.Contains(term);
            users = users.Where(u => EF.Functions.Like(u.DisplayName, pattern, SqlLike.Escape)
                                     || EF.Functions.Like(u.Email!, pattern, SqlLike.Escape));
        }

        return await users
            .OrderBy(u => u.DisplayName)
            .Take(MaxUserRows)
            .Select(u => new AdminUserRow
            {
                Id = u.Id,
                DisplayName = u.DisplayName,
                Email = u.Email ?? string.Empty,
                CreatedAt = u.CreatedAt,
                IsBlocked = u.IsBlocked,
                IsAdmin = db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == adminRoleId),
                AuctionCount = u.AuctionsSold.Count,
                BidCount = u.Bids.Count
            })
            .ToListAsync();
    }

    public async Task<ServiceResult> SetUserBlockedAsync(string userId, bool blocked, string adminId)
    {
        if (userId == adminId)
        {
            return ServiceResult.Fail("No puedes bloquearte a ti mismo.");
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return ServiceResult.Fail("El usuario no existe.");
        }

        if (await userManager.IsInRoleAsync(user, AppRoles.Admin))
        {
            return ServiceResult.Fail("No se puede bloquear a un administrador.");
        }

        user.IsBlocked = blocked;
        var hiddenCount = 0;
        if (blocked)
        {
            // Sus subastas activas dejan de verse y de recibir pujas mientras este bloqueado
            var activeAuctions = await db.Auctions
                .Where(a => a.SellerId == userId && a.Status == AuctionStatus.Active && !a.IsHidden)
                .ToListAsync();
            foreach (var auction in activeAuctions)
            {
                auction.IsHidden = true;
                auction.Version++;
            }

            hiddenCount = activeAuctions.Count;
        }

        // Cambiar el security stamp invalida la cookie de sesion del usuario en la siguiente
        // revalidacion (configurada en Program.cs). UpdateSecurityStampAsync guarda tambien los
        // cambios de las subastas, porque comparten el mismo DbContext: es un solo SaveChanges.
        var result = await userManager.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            return ServiceResult.Fail(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        logger.LogInformation("Usuario {UserId} {Action} por {AdminId}. Subastas ocultadas: {Hidden}",
            userId, blocked ? "bloqueado" : "desbloqueado", adminId, hiddenCount);
        return ServiceResult.Ok();
    }

    // ---------- Subastas ----------

    public async Task<AdminAuctionsViewModel> GetAuctionsAsync(AuctionStatus? status, string? search)
    {
        var auctions = db.Auctions.AsNoTracking();
        if (status is not null)
        {
            auctions = auctions.Where(a => a.Status == status);
        }

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var pattern = SqlLike.Contains(term);
            auctions = auctions.Where(a => EF.Functions.Like(a.Title, pattern, SqlLike.Escape)
                                           || EF.Functions.Like(a.Seller.DisplayName, pattern, SqlLike.Escape));
        }

        var rows = await auctions
            .OrderByDescending(a => a.Id)
            .Take(AdminAuctionsViewModel.MaxRows)
            .Select(a => new AdminAuctionRow
            {
                Id = a.Id,
                Title = a.Title,
                SellerName = a.Seller.DisplayName,
                Status = a.Status,
                IsHidden = a.IsHidden,
                CurrentPrice = a.CurrentPrice,
                BidCount = a.Bids.Count,
                EndsAt = a.EndsAt
            })
            .ToListAsync();

        return new AdminAuctionsViewModel { Status = status, Q = search, Auctions = rows };
    }

    public async Task<ServiceResult> SetAuctionHiddenAsync(int auctionId, bool hidden)
    {
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.Id == auctionId);
        if (auction is null)
        {
            return ServiceResult.NotFound();
        }

        auction.IsHidden = hidden;
        // Una puja en vuelo sobre una subasta que se acaba de ocultar falla por concurrencia
        auction.Version++;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Conflict("La subasta cambió en este momento. Intenta de nuevo.");
        }

        logger.LogInformation("Subasta {AuctionId} {Action} por moderacion", auctionId, hidden ? "ocultada" : "visible");
        return ServiceResult.Ok();
    }

    // ---------- Categorias ----------

    public async Task<List<AdminCategoryRow>> GetCategoriesAsync() =>
        await db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new AdminCategoryRow(c.Id, c.Name, c.Auctions.Count))
            .ToListAsync();

    public async Task<ServiceResult> SaveCategoryAsync(CategoryFormViewModel form)
    {
        var name = form.Name.Trim();
        if (name.Length is < 2 or > Category.NameMaxLength)
        {
            return ServiceResult.Fail($"El nombre debe tener entre 2 y {Category.NameMaxLength} caracteres.");
        }

        var duplicated = await db.Categories
            .AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != (form.Id ?? 0));
        if (duplicated)
        {
            return ServiceResult.Fail("Ya existe una categoría con ese nombre.");
        }

        if (form.Id is null)
        {
            db.Categories.Add(new Category { Name = name });
        }
        else
        {
            var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == form.Id);
            if (category is null)
            {
                return ServiceResult.Fail("La categoría no existe.");
            }

            category.Name = name;
        }

        await db.SaveChangesAsync();
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> DeleteCategoryAsync(int categoryId)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId);
        if (category is null)
        {
            return ServiceResult.Fail("La categoría no existe.");
        }

        // Validacion de negocio; la FK con Restrict la respalda en la base de datos
        if (await db.Auctions.AnyAsync(a => a.CategoryId == categoryId))
        {
            return ServiceResult.Fail("No se puede eliminar: hay subastas en esta categoría.");
        }

        db.Categories.Remove(category);
        await db.SaveChangesAsync();
        return ServiceResult.Ok();
    }

}
