namespace BidNow.Models;

// Nombres de rol centralizados para no repetir strings en [Authorize] y en el seed
public static class AppRoles
{
    public const string Admin = "Admin";
    public const string User = "User";
}
