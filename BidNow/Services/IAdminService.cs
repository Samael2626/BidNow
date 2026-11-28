using BidNow.Models;
using BidNow.ViewModels;

namespace BidNow.Services;

// Operaciones del panel de administracion (moderacion, usuarios, categorias, metricas)
public interface IAdminService
{
    Task<AdminDashboardViewModel> GetDashboardAsync();

    Task<List<AdminUserRow>> GetUsersAsync(string? search);

    // Bloquear oculta sus subastas activas e invalida su sesion. No aplica a administradores.
    Task<ServiceResult> SetUserBlockedAsync(string userId, bool blocked, string adminId);

    Task<AdminAuctionsViewModel> GetAuctionsAsync(AuctionStatus? status, string? search);

    Task<ServiceResult> SetAuctionHiddenAsync(int auctionId, bool hidden);

    Task<List<AdminCategoryRow>> GetCategoriesAsync();

    Task<ServiceResult> SaveCategoryAsync(CategoryFormViewModel form);

    // No se borra una categoria que tenga subastas
    Task<ServiceResult> DeleteCategoryAsync(int categoryId);
}
