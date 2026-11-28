namespace BidNow.Services;

// Arma patrones LIKE seguros para buscar texto literal: se escapan % y _ que escriba el usuario.
// El valor siempre viaja como parametro SQL (EF.Functions.Like), nunca concatenado en la consulta.
public static class SqlLike
{
    public const string Escape = "\\";

    public static string Contains(string term) =>
        "%" + term.Replace(Escape, Escape + Escape).Replace("%", Escape + "%").Replace("_", Escape + "_") + "%";
}
