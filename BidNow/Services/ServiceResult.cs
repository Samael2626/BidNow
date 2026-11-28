namespace BidNow.Services;

// Tipo de error de negocio. El controlador lo traduce a la respuesta HTTP adecuada.
public enum ServiceErrorType
{
    None,
    Validation,
    NotFound,
    Forbidden,
    Conflict
}

// Resultado de una operacion de negocio: exito o error con mensaje.
// Se usa en vez de excepciones para el flujo normal (regla 10).
public class ServiceResult
{
    public bool Succeeded { get; protected init; }
    public string? Error { get; protected init; }
    public ServiceErrorType ErrorType { get; protected init; }

    public static ServiceResult Ok() => new() { Succeeded = true };

    public static ServiceResult Fail(string error) =>
        new() { Error = error, ErrorType = ServiceErrorType.Validation };

    public static ServiceResult NotFound() =>
        new() { Error = "La subasta no existe.", ErrorType = ServiceErrorType.NotFound };

    public static ServiceResult Forbidden() =>
        new() { Error = "No tienes permiso sobre esta subasta.", ErrorType = ServiceErrorType.Forbidden };

    public static ServiceResult Conflict(string error) =>
        new() { Error = error, ErrorType = ServiceErrorType.Conflict };
}

// Variante que ademas devuelve un valor cuando la operacion tiene exito
public class ServiceResult<T> : ServiceResult
{
    public T? Value { get; private init; }

    public static ServiceResult<T> Ok(T value) => new() { Succeeded = true, Value = value };

    // Copia un error de un ServiceResult sin valor
    public static ServiceResult<T> From(ServiceResult error) =>
        new() { Error = error.Error, ErrorType = error.ErrorType };
}
