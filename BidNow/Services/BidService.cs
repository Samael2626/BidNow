using BidNow.Data;
using BidNow.Models;
using BidNow.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BidNow.Services;

// Nucleo del negocio: decide si una puja es valida y la guarda sin corromper el estado
// cuando varias personas pujan al mismo tiempo.
public class BidService(
    ApplicationDbContext db,
    IOptions<AuctionOptions> options,
    ILogger<BidService> logger) : IBidService
{
    // Reintentos ante conflicto de concurrencia antes de rendirse
    private const int MaxConcurrencyAttempts = 3;

    // Tope de cordura para evitar montos absurdos por error de digitacion (cien mil millones)
    public const long MaxBidAmount = 100_000_000_000;

    private const string ConflictMessage = "Otra persona pujó primero, intenta de nuevo.";

    private readonly AuctionOptions _options = options.Value;

    public async Task<ServiceResult<BidPlacedResult>> PlaceBidAsync(int auctionId, string userId, long amount)
    {
        for (var attempt = 1; attempt <= MaxConcurrencyAttempts; attempt++)
        {
            try
            {
                return await TryPlaceBidAsync(auctionId, userId, amount);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Otra puja cambio la subasta (Version) entre nuestra lectura y nuestra escritura.
                // Se descarta lo leido y se vuelve a evaluar TODO con los datos nuevos:
                // puede que nuestra puja ya no alcance el nuevo minimo.
                logger.LogWarning(
                    "Conflicto de concurrencia en subasta {AuctionId}, intento {Attempt} de {Max} (usuario {UserId})",
                    auctionId, attempt, MaxConcurrencyAttempts, userId);
                db.ChangeTracker.Clear();
            }
        }

        logger.LogWarning("Puja rechazada por concurrencia tras {Max} intentos en subasta {AuctionId}",
            MaxConcurrencyAttempts, auctionId);
        return ServiceResult<BidPlacedResult>.From(ServiceResult.Conflict(ConflictMessage));
    }

    private async Task<ServiceResult<BidPlacedResult>> TryPlaceBidAsync(int auctionId, string userId, long amount)
    {
        // La subasta se carga con seguimiento: EF guarda el Version leido para usarlo en el UPDATE
        var auction = await db.Auctions.FirstOrDefaultAsync(a => a.Id == auctionId);
        if (auction is null)
        {
            return ServiceResult<BidPlacedResult>.From(ServiceResult.NotFound());
        }

        var bidder = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.DisplayName, u.IsBlocked })
            .FirstOrDefaultAsync();

        var topBid = await db.Bids.AsNoTracking()
            .Where(b => b.AuctionId == auctionId)
            .OrderByDescending(b => b.Amount)
            .Select(b => new { b.BidderId, b.Amount })
            .FirstOrDefaultAsync();

        var now = DateTime.UtcNow;
        var error = Validate(auction, userId, bidder?.IsBlocked, topBid?.BidderId, amount, now);
        if (error is not null)
        {
            return ServiceResult<BidPlacedResult>.From(ServiceResult.Fail(error));
        }

        var wasExtended = ApplyBid(auction, userId, amount, now);

        // Un solo SaveChanges = una sola transaccion: el INSERT de la puja y el UPDATE de la
        // subasta se confirman juntos o no se confirma ninguno. El UPDATE lleva
        // "WHERE Id = @id AND Version = @versionLeida"; si otra puja ya cambio Version,
        // afecta 0 filas y EF lanza DbUpdateConcurrencyException (capturada arriba).
        await db.SaveChangesAsync();

        var bidCount = await db.Bids.CountAsync(b => b.AuctionId == auctionId);
        logger.LogInformation("Puja aceptada en subasta {AuctionId}: {Amount} por {UserId}{Extended}",
            auctionId, amount, userId, wasExtended ? " (anti-sniping)" : "");

        return ServiceResult<BidPlacedResult>.Ok(new BidPlacedResult(
            auction.Id,
            auction.Title,
            amount,
            bidCount,
            auction.EndsAt,
            now,
            auction.CurrentPrice + auction.MinIncrement,
            NameMasker.MaskName(bidder!.DisplayName),
            topBid?.BidderId,
            wasExtended));
    }

    public async Task<List<MyBidRowViewModel>> GetMyBidsAsync(string userId)
    {
        var rows = await db.Auctions.AsNoTracking()
            .Where(a => a.Bids.Any(b => b.BidderId == userId))
            .Select(a => new
            {
                Row = new MyBidRowViewModel
                {
                    AuctionId = a.Id,
                    Title = a.Title,
                    MainImagePath = a.Images.OrderBy(i => i.SortOrder).Select(i => i.FilePath).FirstOrDefault(),
                    Status = a.Status,
                    IsHidden = a.IsHidden,
                    MyMaxBid = a.Bids.Where(b => b.BidderId == userId).Max(b => b.Amount),
                    CurrentPrice = a.CurrentPrice,
                    EndsAt = a.EndsAt
                },
                a.WinnerId,
                LeaderId = a.Bids.OrderByDescending(b => b.Amount).Select(b => b.BidderId).FirstOrDefault()
            })
            .ToListAsync();

        foreach (var item in rows)
        {
            item.Row.State = CalculateState(item.Row.Status, item.LeaderId == userId, item.WinnerId == userId);
        }

        // Primero las activas (las que terminan antes arriba), luego las finalizadas mas recientes
        return rows.Select(r => r.Row)
            .OrderByDescending(r => r.IsActive)
            .ThenBy(r => r.IsActive ? r.EndsAt.Ticks : -r.EndsAt.Ticks)
            .ToList();
    }

    private static MyBidState CalculateState(AuctionStatus status, bool isLeader, bool isWinner) => status switch
    {
        AuctionStatus.Active => isLeader ? MyBidState.Winning : MyBidState.Outbid,
        AuctionStatus.Closed or AuctionStatus.Delivered => isWinner ? MyBidState.Won : MyBidState.Lost,
        _ => MyBidState.Cancelled
    };

    // Reglas 1 a 4. Devuelve el mensaje de error o null si la puja es valida.
    private string? Validate(Auction auction, string userId, bool? bidderIsBlocked, string? leaderId,
        long amount, DateTime now)
    {
        if (bidderIsBlocked is null)
        {
            return "Tu usuario no existe.";
        }

        if (bidderIsBlocked.Value)
        {
            return "Tu cuenta está bloqueada: no puedes pujar.";
        }

        if (auction.Status != AuctionStatus.Active || auction.IsHidden)
        {
            return "Esta subasta no está activa.";
        }

        if (auction.EndsAt <= now)
        {
            return "Esta subasta ya terminó.";
        }

        if (auction.SellerId == userId)
        {
            return "No puedes pujar en tu propia subasta.";
        }

        if (leaderId == userId)
        {
            return "Ya eres el mayor postor: no puedes superarte a ti mismo.";
        }

        // Regla 1: sin pujas basta el precio inicial; con pujas, precio actual + incremento
        var minimum = leaderId is null ? auction.StartingPrice : auction.CurrentPrice + auction.MinIncrement;
        if (amount < minimum)
        {
            return $"La puja mínima es {ColombiaFormat.Money(minimum)}.";
        }

        if (amount > MaxBidAmount)
        {
            return $"El monto máximo permitido es {ColombiaFormat.Money(MaxBidAmount)}.";
        }

        return null;
    }

    // Registra la puja y actualiza la subasta. Devuelve true si se aplico anti-sniping.
    private bool ApplyBid(Auction auction, string userId, long amount, DateTime now)
    {
        db.Bids.Add(new Bid { AuctionId = auction.Id, BidderId = userId, Amount = amount, PlacedAt = now });

        auction.CurrentPrice = amount;
        auction.Version++;

        // Regla 5 (anti-sniping): una puja en los ultimos N minutos extiende el cierre N minutos,
        // para que los demas tengan tiempo de responder y no gane quien puja en el ultimo segundo.
        var window = TimeSpan.FromMinutes(_options.AntiSnipingMinutes);
        if (auction.EndsAt - now > window)
        {
            return false;
        }

        auction.EndsAt = auction.EndsAt.Add(window);
        return true;
    }
}
