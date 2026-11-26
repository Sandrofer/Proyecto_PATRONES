using System.Text.RegularExpressions;

namespace Pos.Shared;

// Validación de entradas compartida por la API y el navegador (RNF-09: validación
// de entradas). El navegador la usa para dar respuesta inmediata; la API la aplica
// de nuevo porque nunca se confía en el navegador.
public static partial class InputRules
{
    // Longitud máxima de un texto de búsqueda.
    public const int MaxSearchLength = 50;
    // Longitud máxima del usuario de inicio de sesión.
    public const int MaxUsernameLength = 50;
    // Decimales permitidos en un porcentaje.
    public const int MaxPercentDecimals = 2;

    // Letras (con tildes y ñ), números, espacios y los símbolos que
    // aparecen en nombres y códigos de producto: - . _ /
    [GeneratedRegex(@"^[\p{L}\p{N} .\-_/]*$")]
    private static partial Regex SearchPattern();

    // Usuarios de Odoo: letras, números y . _ - @ (también usuarios tipo correo).
    [GeneratedRegex(@"^[\p{L}\p{N}._\-@]+$")]
    private static partial Regex UsernamePattern();

    public const int MaxQuantityPerLine = 999;
    public const int MaxLines = 50;
    public const int MinNameLength = 3;
    public const int MaxNameLength = 80;

    // Nombres de persona: letras (con tildes), espacios y . ' -
    [GeneratedRegex(@"^[\p{L} .'\-]+$")]
    private static partial Regex PersonNamePattern();

    // Valida el nombre del cliente: entre 3 y 80 caracteres y solo letras y . ' -
    // Devuelve el mensaje de error, o null si es válido.
    public static string? ValidatePersonName(string? text)
    {
        // Se normalizan los espacios repetidos antes de validar.
        string value = string.Join(' ', (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (value.Length < MinNameLength)
            return $"Ingrese el nombre del cliente (mínimo {MinNameLength} letras).";
        if (value.Length > MaxNameLength)
            return $"El nombre del cliente no puede superar {MaxNameLength} caracteres.";
        return PersonNamePattern().IsMatch(value) ? null : "El nombre del cliente solo puede contener letras.";
    }

    // Mensajes de error cuando hay caracteres no permitidos.
    public const string SearchCharactersMessage =
        "La búsqueda solo admite letras, números, espacios y los símbolos - . _ /";
    public const string UsernameCharactersMessage =
        "El usuario solo admite letras, números y los símbolos . _ - @";

    // Devuelve un mensaje de error o null cuando el texto es aceptable.
    public static string? ValidateSearch(string? text)
    {
        string value = text?.Trim() ?? "";
        if (value.Length > MaxSearchLength)
            return $"La búsqueda admite como máximo {MaxSearchLength} caracteres.";
        return SearchPattern().IsMatch(value) ? null : SearchCharactersMessage;
    }

    // Códigos de producto (referencia interna / código de barras): letras, números y - . _ /
    public const int MaxCodeLength = 30;
    public const string CodeCharactersMessage =
        "El código solo admite letras, números y los símbolos - . _ /";

    [GeneratedRegex(@"^[\p{L}\p{N}.\-_/]*$")]
    private static partial Regex CodePattern();

    // Valida el filtro de código de producto (sin espacios). Vacío es válido.
    public static string? ValidateProductCode(string? text)
    {
        string value = text?.Trim() ?? "";
        if (value.Length > MaxCodeLength)
            return $"El código admite como máximo {MaxCodeLength} caracteres.";
        return CodePattern().IsMatch(value) ? null : CodeCharactersMessage;
    }

    // Filtro por nombre de cliente (historial): mismos caracteres que un nombre de cliente; se permite vacío.
    public const string NameFilterMessage =
        "El cliente solo puede contener letras, espacios y los símbolos . ' -";

    public static string? ValidateNameFilter(string? text)
    {
        string value = text?.Trim() ?? "";
        if (value.Length > MaxNameLength)
            return $"El nombre admite como máximo {MaxNameLength} caracteres.";
        return value.Length == 0 || PersonNamePattern().IsMatch(value) ? null : NameFilterMessage;
    }

    // Valida el usuario de inicio de sesión: obligatorio, hasta 50 caracteres y solo letras, números y . _ - @
    public static string? ValidateUsername(string? text)
    {
        string value = text?.Trim() ?? "";
        if (value.Length == 0)
            return "Ingrese el usuario.";
        if (value.Length > MaxUsernameLength)
            return $"El usuario admite como máximo {MaxUsernameLength} caracteres.";
        return UsernamePattern().IsMatch(value) ? null : UsernameCharactersMessage;
    }

    // Indica si un número tiene como máximo la cantidad de decimales dada (por defecto 2).
    public static bool HasValidDecimals(decimal value, int decimals = MaxPercentDecimals) =>
        decimal.Round(value, decimals) == value;
}
