using BidNow.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BidNow.Data;

// Llena la base con datos demo. Solo se ejecuta en Development y es idempotente:
// cada bloque revisa si ya existen datos antes de insertar.
public class DbSeeder(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<SeedOptions> seedOptions,
    ILogger<DbSeeder> logger)
{
    private const string SeedImageFolder = "/seed/";

    private readonly SeedOptions _options = seedOptions.Value;

    // Datos de un usuario demo: clave interna, email, nombre visible
    private static readonly (string Key, string Email, string DisplayName)[] DemoUsers =
    [
        ("laura", "laura@bidnow.local", "Laura Gómez"),
        ("carlos", "carlos@bidnow.local", "Carlos Ruiz"),
        ("sofia", "sofia@bidnow.local", "Sofía Martínez")
    ];

    private static readonly string[] DemoCategories =
    [
        "Tecnología", "Hogar", "Moda", "Deportes", "Coleccionables", "Arte", "Vehículos", "Libros y música"
    ];

    public async Task SeedAsync()
    {
        await db.Database.MigrateAsync();

        await SeedRolesAsync();
        await SeedAdminAsync();
        var users = await SeedUsersAsync();
        var categories = await SeedCategoriesAsync();
        await SeedAuctionsAsync(users, categories);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in new[] { AppRoles.Admin, AppRoles.User })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }
    }

    private async Task SeedAdminAsync()
    {
        await EnsureUserAsync(_options.AdminEmail, "Administrador", _options.AdminPassword, AppRoles.Admin);
    }

    private async Task<Dictionary<string, ApplicationUser>> SeedUsersAsync()
    {
        var users = new Dictionary<string, ApplicationUser>();
        foreach (var (key, email, displayName) in DemoUsers)
        {
            users[key] = await EnsureUserAsync(email, displayName, _options.UserPassword, AppRoles.User);
        }

        return users;
    }

    private async Task<ApplicationUser> EnsureUserAsync(string email, string displayName, string password, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                // Falla ruidosa: si la contrasena de configuracion no cumple la politica, se avisa al arrancar
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"No se pudo crear el usuario seed {email}: {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }

    private async Task<Dictionary<string, Category>> SeedCategoriesAsync()
    {
        if (!await db.Categories.AnyAsync())
        {
            db.Categories.AddRange(DemoCategories.Select(name => new Category { Name = name }));
            await db.SaveChangesAsync();
        }

        return await db.Categories.ToDictionaryAsync(c => c.Name);
    }

    private async Task SeedAuctionsAsync(Dictionary<string, ApplicationUser> users,
        Dictionary<string, Category> categories)
    {
        if (await db.Auctions.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;
        foreach (var demo in BuildDemoAuctions())
        {
            db.Auctions.Add(CreateAuction(demo, users, categories, now));
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Seed: subastas demo creadas");
    }

    private static Auction CreateAuction(DemoAuction demo, Dictionary<string, ApplicationUser> users,
        Dictionary<string, Category> categories, DateTime now)
    {
        var auction = new Auction
        {
            Title = demo.Title,
            Description = demo.Description,
            CategoryId = categories[demo.Category].Id,
            SellerId = users[demo.Seller].Id,
            StartingPrice = demo.StartingPrice,
            MinIncrement = demo.MinIncrement,
            CurrentPrice = demo.StartingPrice,
            Status = demo.Status,
            StartsAt = now.AddHours(demo.StartsInHours),
            EndsAt = now.AddHours(demo.EndsInHours)
        };

        for (var i = 0; i < demo.Images.Length; i++)
        {
            auction.Images.Add(new AuctionImage { FilePath = SeedImageFolder + demo.Images[i], SortOrder = i });
        }

        AddBids(auction, demo.Bids, users, now);

        // Una subasta cerrada queda con el mayor postor como ganador
        if (auction.Status == AuctionStatus.Closed && auction.Bids.Count > 0)
        {
            auction.WinnerId = auction.Bids.MaxBy(b => b.Amount)!.BidderId;
        }

        return auction;
    }

    // Reparte las pujas en el tiempo entre el inicio y el fin (o ahora, si sigue activa)
    // y deja CurrentPrice y Version consistentes como si hubieran entrado por BidService.
    private static void AddBids(Auction auction, (string Bidder, long Amount)[] bids,
        Dictionary<string, ApplicationUser> users, DateTime now)
    {
        if (bids.Length == 0)
        {
            return;
        }

        var lastMoment = auction.EndsAt < now ? auction.EndsAt : now;
        var step = (lastMoment - auction.StartsAt) / (bids.Length + 1);

        for (var i = 0; i < bids.Length; i++)
        {
            auction.Bids.Add(new Bid
            {
                BidderId = users[bids[i].Bidder].Id,
                Amount = bids[i].Amount,
                PlacedAt = auction.StartsAt + step * (i + 1)
            });
            auction.CurrentPrice = bids[i].Amount;
            auction.Version++;
        }
    }

    private record DemoAuction(
        string Title,
        string Description,
        string Category,
        string Seller,
        long StartingPrice,
        long MinIncrement,
        AuctionStatus Status,
        double StartsInHours,
        double EndsInHours,
        string[] Images,
        (string Bidder, long Amount)[] Bids);

    // Horas relativas a "ahora": negativo = en el pasado. Montos en pesos colombianos.
    private static IEnumerable<DemoAuction> BuildDemoAuctions() =>
    [
        new("iPhone 13 128 GB",
            "iPhone 13 color azul, 128 GB, batería al 87 %. Incluye caja y cable original. Sin golpes.",
            "Tecnología", "laura", 1_500_000, 50_000, AuctionStatus.Active, -20, 26,
            ["iphone-1.jpg", "iphone-2.svg"],
            [("carlos", 1_500_000), ("sofia", 1_550_000), ("carlos", 1_650_000)]),

        new("Bicicleta de ruta talla 54",
            "Marco de aluminio, grupo Shimano Claris de 16 velocidades. Mantenimiento al día.",
            "Deportes", "carlos", 2_800_000, 100_000, AuctionStatus.Active, -48, 3,
            ["bicicleta-1.jpg", "bicicleta-2.svg"],
            [("laura", 2_800_000), ("sofia", 2_900_000), ("laura", 3_000_000), ("sofia", 3_200_000)]),

        new("Sofá cama tres puestos",
            "Sofá cama gris en tela antifluidos. Se entrega desarmado. Recoger en Medellín.",
            "Hogar", "laura", 600_000, 20_000, AuctionStatus.Active, -5, 48,
            ["sofa-1.jpg"],
            []),

        new("Chaqueta de cuero vintage",
            "Chaqueta de cuero genuino talla M, estilo años 80. Muy buen estado.",
            "Moda", "carlos", 250_000, 10_000, AuctionStatus.Active, -30, 0.5,
            ["chaqueta-1.jpg"],
            [("sofia", 250_000), ("laura", 270_000)]),

        new("Colección de monedas antiguas de Colombia",
            "Lote de 25 monedas colombianas entre 1940 y 1980, con estuche.",
            "Coleccionables", "laura", 400_000, 20_000, AuctionStatus.Active, -10, 120,
            ["monedas-1.jpg"],
            [("sofia", 400_000)]),

        new("Óleo sobre lienzo: paisaje cafetero",
            "Pintura original de 60 x 80 cm firmada por el autor. Incluye marco en madera.",
            "Arte", "carlos", 900_000, 50_000, AuctionStatus.Active, -2, 96,
            ["oleo-1.jpg"],
            []),

        new("Consola PlayStation 5 con dos controles",
            "PS5 edición con lector de discos, dos controles DualSense y tres juegos físicos.",
            "Tecnología", "sofia", 2_000_000, 50_000, AuctionStatus.Active, -36, 24,
            ["ps5-1.jpg", "ps5-2.svg"],
            [("carlos", 2_000_000), ("laura", 2_050_000), ("carlos", 2_150_000), ("laura", 2_200_000)]),

        new("Lámpara de pie estilo industrial",
            "Lámpara de pie en metal negro con bombillo vintage incluido. Altura 1,60 m.",
            "Hogar", "sofia", 150_000, 5_000, AuctionStatus.Active, -12, 10,
            ["lampara-1.jpg"],
            [("carlos", 150_000), ("laura", 160_000)]),

        new("Vinilos clásicos de salsa (lote de 10)",
            "Diez discos de vinilo de salsa clásica de los 70, en buen estado y con carátula original.",
            "Libros y música", "sofia", 300_000, 10_000, AuctionStatus.Closed, -120, -24,
            ["vinilos-1.jpg"],
            [("laura", 300_000), ("carlos", 320_000), ("laura", 350_000)]),

        new("Casco de moto certificado talla M",
            "Casco integral certificado, visor antiempañante. Sin caídas. Borrador sin publicar.",
            "Vehículos", "carlos", 180_000, 10_000, AuctionStatus.Draft, 24, 24 * 8,
            ["casco-1.jpg"],
            []),

        new("Cámara digital con objetivo",
            "Cámara con correa y objetivo incluidos. Se entrega con batería cargada.",
            "Tecnología", "sofia", 850_000, 25_000, AuctionStatus.Active, -4, 2.0 / 60,
            ["camara.jpg"], []),

        new("Audífonos de diadema",
            "Audífonos acolchados para escuchar música en casa.",
            "Tecnología", "carlos", 120_000, 5_000, AuctionStatus.Active, -6, 3.0 / 60,
            ["audifonos.jpg"], [("laura", 120_000)])
    ];
}
