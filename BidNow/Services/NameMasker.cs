namespace BidNow.Services;

// Oculta parcialmente el nombre de un postor para mostrarlo en publico: "Samuel" -> "Sa***l"
public static class NameMasker
{
    private const string Mask = "***";
    private const int VisiblePrefix = 2;

    public static string MaskName(string? name)
    {
        var clean = (name ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return Mask;
        }

        // Nombres muy cortos: solo la primera letra, para no revelarlos completos
        if (clean.Length <= VisiblePrefix + 1)
        {
            return clean[0] + Mask;
        }

        return clean[..VisiblePrefix] + Mask + clean[^1];
    }
}
