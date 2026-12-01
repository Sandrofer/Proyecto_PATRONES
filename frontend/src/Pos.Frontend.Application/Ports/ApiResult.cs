namespace Pos.Frontend.Application;

// Resultado de una llamada a la API: o un valor, o un error que la interfaz puede mostrar.
public sealed record ApiResult<T>(T? Value, string? Error, IReadOnlyDictionary<string, string[]>? FieldErrors = null, int? StatusCode = null)
{
    public bool IsSuccess => Error is null;

    // Verdadero cuando la solicitud pudo no llegar al servidor o se perdió su respuesta.
    public bool IsCommunicationFailure => StatusCode is null && Error is not null;

    // Crea un resultado exitoso.
    public static ApiResult<T> Ok(T value, int? statusCode = 200) => new(value, null, null, statusCode);
    // Crea un resultado con error (y, opcionalmente, los errores por campo).
    public static ApiResult<T> Fail(string error, IReadOnlyDictionary<string, string[]>? fields = null, int? statusCode = null) =>
        new(default, error, fields, statusCode);

    // Mensaje de error junto con el detalle de cada campo.
    public string FullError => FieldErrors is { Count: > 0 }
        ? $"{Error} {string.Join(" ", FieldErrors.Values.SelectMany(v => v))}"
        : Error ?? "";
}
