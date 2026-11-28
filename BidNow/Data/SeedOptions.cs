namespace BidNow.Data;

// Credenciales de desarrollo para el seed (seccion "Seed" de appsettings.Development.json).
// Nunca van en el codigo; en otros ambientes se pueden poner con user-secrets.
public class SeedOptions
{
    public const string SectionName = "Seed";

    public string AdminEmail { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;
    public string UserPassword { get; set; } = string.Empty;
}
