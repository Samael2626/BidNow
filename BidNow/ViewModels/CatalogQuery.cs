namespace BidNow.ViewModels;

public enum CatalogSort
{
    EndingSoon,
    Newest,
    PriceAsc,
    PriceDesc
}

public enum CatalogStatusFilter
{
    Active,
    Finished,
    All
}

// Parametros del catalogo que llegan por query string (?q=...&categoryId=...&page=...)
public class CatalogQuery
{
    public const int PageSize = 12;
    public const int MaxSearchLength = 100;

    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public CatalogStatusFilter Status { get; set; } = CatalogStatusFilter.Active;
    public CatalogSort Sort { get; set; } = CatalogSort.EndingSoon;
    public int Page { get; set; } = 1;

    // Valores de la ruta para armar los links de paginacion conservando los filtros
    public Dictionary<string, string> ToRouteValues(int page)
    {
        var values = new Dictionary<string, string>
        {
            ["status"] = Status.ToString(),
            ["sort"] = Sort.ToString(),
            ["page"] = page.ToString()
        };
        if (!string.IsNullOrWhiteSpace(Q))
        {
            values["q"] = Q;
        }

        if (CategoryId is not null)
        {
            values["categoryId"] = CategoryId.Value.ToString();
        }

        return values;
    }
}
