namespace Pos.Application;

// Datos de entrada no válidos (400). Los errores se agrupan por campo.
public sealed class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("Los datos enviados no son válidos.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;

    // Atajo para crear un error de un solo campo con un solo mensaje.
    public static ValidationException For(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });
}
