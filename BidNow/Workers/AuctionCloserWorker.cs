using BidNow.Hubs;
using BidNow.Services;
using Microsoft.Extensions.Options;

namespace BidNow.Workers;

// Regla 7: cada N segundos (configuracion) cierra las subastas activas vencidas.
// Un BackgroundService es singleton y vive toda la aplicacion, pero el DbContext es scoped:
// por eso en cada ciclo se crea un scope nuevo con IServiceScopeFactory.
public class AuctionCloserWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<AuctionOptions> options,
    ILogger<AuctionCloserWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(options.Value.WorkerIntervalSeconds);
        logger.LogInformation("Worker de cierre iniciado. Intervalo: {Interval}", interval);

        using var timer = new PeriodicTimer(interval);
        do
        {
            await CloseExpiredAsync(stoppingToken);
        }
        while (await WaitNextTickAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // La aplicacion se esta apagando
            return false;
        }
    }

    private async Task CloseExpiredAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var auctionService = scope.ServiceProvider.GetRequiredService<IAuctionService>();
            var notifier = scope.ServiceProvider.GetRequiredService<IAuctionNotifier>();

            var closed = await auctionService.CloseExpiredAuctionsAsync(stoppingToken);
            foreach (var auction in closed)
            {
                await notifier.AuctionClosedAsync(auction);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Apagado normal
        }
        catch (Exception ex)
        {
            // Un error en un ciclo no debe matar el worker: se registra y se intenta en el siguiente
            logger.LogError(ex, "Error cerrando subastas vencidas");
        }
    }
}
