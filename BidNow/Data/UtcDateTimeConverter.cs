using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BidNow.Data;

// SQLite guarda DateTime como texto y al leerlo pierde el Kind (queda Unspecified).
// Este conversor garantiza que todo DateTime entre como UTC y salga marcado como UTC,
// asi la conversion a hora de Colombia en las vistas siempre es correcta.
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => ToUtc(value),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc))
{
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
