namespace BidNow.Services;

// Valores de negocio configurables (seccion "Auction" de appsettings.json).
// Evita numeros magicos en los servicios y el worker.
public class AuctionOptions
{
    public const string SectionName = "Auction";

    // Incremento minimo sugerido al crear una subasta, en pesos
    public long MinIncrementDefault { get; set; } = 1000;

    // Si una puja entra en los ultimos N minutos, el cierre se extiende N minutos
    public int AntiSnipingMinutes { get; set; } = 2;

    // Cada cuanto revisa el worker las subastas vencidas
    public int WorkerIntervalSeconds { get; set; } = 30;

    public int MaxImages { get; set; } = 5;

    public int MaxImageMb { get; set; } = 3;

    // Duracion minima de una subasta al publicarla
    public int MinDurationHours { get; set; } = 1;

    // Rate limit del endpoint de pujar: maximo N pujas por usuario en una ventana de X segundos
    public int BidRateLimitPermits { get; set; } = 5;
    public int BidRateLimitWindowSeconds { get; set; } = 10;
}
