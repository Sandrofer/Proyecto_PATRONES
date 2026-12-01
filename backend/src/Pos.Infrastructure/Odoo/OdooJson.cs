using System.Globalization;
using System.Text.Json.Nodes;

namespace Pos.Infrastructure.Odoo;

// Ayudas para armar solicitudes y leer respuestas JSON de Odoo.
static class OdooJson
{
    // Comando del ORM de Odoo (0, 0, valores) = crear un registro relacionado.
    public static JsonArray Create(JsonObject values) => new(0, 0, values);

    // Condición de un dominio de Odoo: [campo, operador, valor].
    public static JsonArray Cond(string field, string op, JsonNode? value) => new(field, op, value);

    // Odoo devuelve `false` para los valores vacíos, así que todos los lectores lo toleran.
    public static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
    public static int Int(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;
    public static bool Bool(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    public static decimal Dec(JsonNode? n) => n is JsonValue v && v.TryGetValue<decimal>(out var d) ? d : 0m;
    public static List<int> IdList(JsonNode? n) => n is JsonArray a ? a.Select(Int).ToList() : [];

    // Un campo "many2one" de Odoo llega como [id, nombre]; estos métodos leen cada parte.
    public static int Many2OneId(JsonNode? n) => n is JsonArray a && a.Count > 0 ? Int(a[0]) : 0;
    public static string? Many2OneName(JsonNode? n) => n is JsonArray a && a.Count > 1 ? Str(a[1]) : null;

    // Odoo 20 devuelve los campos binarios como {"content": base64, ...}; las versiones anteriores como texto.
    public static string? Image(JsonNode? n) => n is JsonObject o ? Str(o["content"]) : Str(n);

    // Convierte una fecha de Odoo (UTC) a DateTime; si no se puede, devuelve la fecha mínima.
    public static DateTime Date(JsonNode? n) =>
        DateTime.TryParse(Str(n), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d)
            ? d : DateTime.MinValue;
}
