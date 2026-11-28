using BidNow.Data;
using BidNow.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BidNow.Tests;

// Base SQLite real en un archivo temporal, una por test.
// Se usa SQLite y no el proveedor InMemory porque InMemory no respeta los tokens de
// concurrencia ni las restricciones de la base, y justo eso es lo que se quiere probar.
public sealed class TestDatabase : IDisposable
{
    public const string SellerId = "seller";
    public const string AliceId = "alice";
    public const string BobId = "bob";
    public const string BlockedId = "blocked";

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"bidnow-test-{Guid.NewGuid():N}.db");

    public TestDatabase()
    {
        using var db = CreateContext();
        db.Database.EnsureCreated();
        SeedUsersAndCategory(db);
    }

    // Cada llamada crea un DbContext nuevo, como si fuera otra peticion web
    public ApplicationDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"DataSource={_path}")
            .AddInterceptors(interceptors)
            .Options;
        return new ApplicationDbContext(options);
    }

    private static void SeedUsersAndCategory(ApplicationDbContext db)
    {
        db.Users.AddRange(
            NewUser(SellerId, "Vendedor"),
            NewUser(AliceId, "Alice"),
            NewUser(BobId, "Roberto"),
            NewUser(BlockedId, "Bloqueado", isBlocked: true));
        db.Categories.Add(new Category { Id = 1, Name = "Pruebas" });
        db.SaveChanges();
    }

    private static ApplicationUser NewUser(string id, string name, bool isBlocked = false) => new()
    {
        Id = id,
        UserName = id,
        NormalizedUserName = id.ToUpperInvariant(),
        Email = $"{id}@test.local",
        DisplayName = name,
        IsBlocked = isBlocked
    };

    // Crea una subasta activa de 100.000 con incremento de 5.000 que termina en "endsIn"
    public int CreateActiveAuction(TimeSpan endsIn, long startingPrice = 100_000, long minIncrement = 5_000)
    {
        using var db = CreateContext();
        var auction = new Auction
        {
            Title = "Subasta de prueba",
            Description = "Descripcion de prueba",
            StartingPrice = startingPrice,
            MinIncrement = minIncrement,
            CurrentPrice = startingPrice,
            StartsAt = DateTime.UtcNow.AddHours(-1),
            EndsAt = DateTime.UtcNow.Add(endsIn),
            Status = AuctionStatus.Active,
            SellerId = SellerId,
            CategoryId = 1
        };
        db.Auctions.Add(auction);
        db.SaveChanges();
        return auction.Id;
    }

    public Auction GetAuction(int id)
    {
        using var db = CreateContext();
        return db.Auctions.AsNoTracking().Include(a => a.Bids).Single(a => a.Id == id);
    }

    public void Dispose()
    {
        // El pool de conexiones mantiene el archivo abierto; hay que soltarlo antes de borrarlo
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}
