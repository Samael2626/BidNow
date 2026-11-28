using BidNow.Data;
using BidNow.Services;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BidNow.Tests;

public sealed class BidServiceTests : IDisposable
{
    private const int AntiSnipingMinutes = 2;

    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static BidService CreateService(ApplicationDbContext db) =>
        new(db, Options.Create(new AuctionOptions { AntiSnipingMinutes = AntiSnipingMinutes }),
            NullLogger<BidService>.Instance);

    private async Task<ServiceResult<BidPlacedResult>> PlaceBidAsync(int auctionId, string userId, long amount)
    {
        await using var db = _database.CreateContext();
        return await CreateService(db).PlaceBidAsync(auctionId, userId, amount);
    }

    // ---------- Los 6 casos pedidos ----------

    [Fact]
    public async Task ValidBid_IsAccepted_AndUpdatesPriceAndVersion()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));

        var first = await PlaceBidAsync(auctionId, TestDatabase.AliceId, 100_000);   // primera puja = precio inicial
        var second = await PlaceBidAsync(auctionId, TestDatabase.BobId, 105_000);    // actual + incremento exacto

        Assert.True(first.Succeeded, first.Error);
        Assert.True(second.Succeeded, second.Error);
        Assert.Equal(TestDatabase.AliceId, second.Value!.PreviousLeaderId);
        Assert.Equal(2, second.Value.BidCount);

        var auction = _database.GetAuction(auctionId);
        Assert.Equal(105_000, auction.CurrentPrice);
        Assert.Equal(2, auction.Version);
        Assert.Equal(2, auction.Bids.Count);
    }

    [Fact]
    public async Task BidBelowMinimum_IsRejected()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));
        await PlaceBidAsync(auctionId, TestDatabase.AliceId, 100_000);

        // Minimo = 100.000 + 5.000; 104.999 no alcanza
        var result = await PlaceBidAsync(auctionId, TestDatabase.BobId, 104_999);

        Assert.False(result.Succeeded);
        Assert.Contains("mínima", result.Error);
        Assert.Equal(100_000, _database.GetAuction(auctionId).CurrentPrice);
    }

    [Fact]
    public async Task FirstBidBelowStartingPrice_IsRejected()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));

        var result = await PlaceBidAsync(auctionId, TestDatabase.AliceId, 99_999);

        Assert.False(result.Succeeded);
        Assert.Empty(_database.GetAuction(auctionId).Bids);
    }

    [Fact]
    public async Task SellerBiddingOnOwnAuction_IsRejected()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));

        var result = await PlaceBidAsync(auctionId, TestDatabase.SellerId, 200_000);

        Assert.False(result.Succeeded);
        Assert.Contains("propia subasta", result.Error);
        Assert.Empty(_database.GetAuction(auctionId).Bids);
    }

    [Fact]
    public async Task BidOnExpiredAuction_IsRejected()
    {
        // Vencida hace un minuto pero todavia Active (el worker aun no la cerro)
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromMinutes(-1));

        var result = await PlaceBidAsync(auctionId, TestDatabase.AliceId, 200_000);

        Assert.False(result.Succeeded);
        Assert.Contains("terminó", result.Error);
        Assert.Empty(_database.GetAuction(auctionId).Bids);
    }

    [Fact]
    public async Task BidInLastMinutes_ExtendsEndsAt()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromSeconds(60));
        var originalEndsAt = _database.GetAuction(auctionId).EndsAt;

        var result = await PlaceBidAsync(auctionId, TestDatabase.AliceId, 100_000);

        Assert.True(result.Succeeded, result.Error);
        Assert.True(result.Value!.WasExtended);
        var newEndsAt = _database.GetAuction(auctionId).EndsAt;
        Assert.Equal(originalEndsAt.AddMinutes(AntiSnipingMinutes), newEndsAt, TimeSpan.FromMilliseconds(1));
        Assert.Equal(newEndsAt, result.Value.EndsAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task BidFarFromEnd_DoesNotExtendEndsAt()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));
        var originalEndsAt = _database.GetAuction(auctionId).EndsAt;

        var result = await PlaceBidAsync(auctionId, TestDatabase.AliceId, 100_000);

        Assert.False(result.Value!.WasExtended);
        Assert.Equal(originalEndsAt, _database.GetAuction(auctionId).EndsAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task LeaderOutbiddingThemself_IsRejected()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));
        await PlaceBidAsync(auctionId, TestDatabase.AliceId, 100_000);

        var result = await PlaceBidAsync(auctionId, TestDatabase.AliceId, 150_000);

        Assert.False(result.Succeeded);
        Assert.Contains("mayor postor", result.Error);
        Assert.Equal(100_000, _database.GetAuction(auctionId).CurrentPrice);
    }

    [Fact]
    public async Task BlockedUser_CannotBid()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));

        var result = await PlaceBidAsync(auctionId, TestDatabase.BlockedId, 200_000);

        Assert.False(result.Succeeded);
        Assert.Contains("bloqueada", result.Error);
    }

    // ---------- Concurrencia ----------

    // Simula la carrera de forma determinista: Alice lee la subasta, y JUSTO antes de que
    // guarde, Bob puja y confirma. Cuando Alice intenta guardar, su Version ya no coincide.
    [Fact]
    public async Task ConcurrentBids_SameAmount_OnlyOneWins_AndPriceIsNotCorrupted()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));
        var bobResult = (ServiceResult<BidPlacedResult>?)null;
        var interceptor = new RunOnceBeforeSave(async () =>
            bobResult = await PlaceBidAsync(auctionId, TestDatabase.BobId, 100_000));

        await using var aliceDb = _database.CreateContext(interceptor);
        var aliceResult = await CreateService(aliceDb).PlaceBidAsync(auctionId, TestDatabase.AliceId, 100_000);

        // Bob gano la carrera. Alice choco con la concurrencia, reintento con datos frescos
        // y su monto ya no alcanza el nuevo minimo (105.000).
        Assert.True(bobResult!.Succeeded, bobResult.Error);
        Assert.False(aliceResult.Succeeded);
        Assert.Contains("mínima", aliceResult.Error);

        var auction = _database.GetAuction(auctionId);
        Assert.Equal(100_000, auction.CurrentPrice);
        Assert.Equal(1, auction.Version);
        Assert.Single(auction.Bids);
        Assert.Equal(TestDatabase.BobId, auction.Bids.Single().BidderId);
    }

    [Fact]
    public async Task ConcurrentBids_HigherBidRetries_AndBothAreRecordedInOrder()
    {
        var auctionId = _database.CreateActiveAuction(TimeSpan.FromHours(5));
        var interceptor = new RunOnceBeforeSave(async () =>
            await PlaceBidAsync(auctionId, TestDatabase.BobId, 100_000));

        await using var aliceDb = _database.CreateContext(interceptor);
        var aliceResult = await CreateService(aliceDb).PlaceBidAsync(auctionId, TestDatabase.AliceId, 120_000);

        // El reintento de Alice vuelve a validar contra el precio nuevo y 120.000 sigue siendo valido
        Assert.True(aliceResult.Succeeded, aliceResult.Error);
        Assert.Equal(TestDatabase.BobId, aliceResult.Value!.PreviousLeaderId);

        var auction = _database.GetAuction(auctionId);
        Assert.Equal(120_000, auction.CurrentPrice);
        Assert.Equal(2, auction.Version);
        Assert.Equal(2, auction.Bids.Count);
    }

    // Ejecuta una accion una sola vez, justo antes del primer SaveChanges del DbContext
    private sealed class RunOnceBeforeSave(Func<Task> action) : SaveChangesInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await action();
            }

            return result;
        }
    }
}
