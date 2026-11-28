using System.Globalization;

namespace BidNow.Services;

// En base de datos todo es UTC; al usuario se le muestra hora de Colombia y pesos colombianos.
public static class ColombiaFormat
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    // La hora que escribe el usuario en el formulario es hora de Colombia
    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    public static string Date(DateTime utc) => ToLocal(utc).ToString("dd/MM/yyyy h:mm tt", Culture);

    // Medianoche de hoy en Colombia, expresada en UTC (para contar "pujas del dia")
    public static DateTime StartOfTodayUtc() => ToUtc(ToLocal(DateTime.UtcNow).Date);

    public static string MonthYear(DateTime utc) => ToLocal(utc).ToString("MMMM 'de' yyyy", Culture);

    // Promedio de calificacion con formato colombiano fijo (ej. "4,5"), sin depender de la cultura del PC
    public static string Score(double average) => average.ToString("0.0", Culture);

    public static string Money(long pesos) => "$ " + pesos.ToString("N0", Culture);
}
