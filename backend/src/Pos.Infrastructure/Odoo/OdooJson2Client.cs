using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pos.Application;

namespace Pos.Infrastructure.Odoo;

// Opciones de conexión a Odoo (sección "Odoo" de la configuración).
public sealed class OdooOptions
{
    public const string Section = "Odoo";

    // Dirección base de Odoo.
    public string BaseUrl { get; set; } = "http://localhost:8069";
    // Nombre de la base de datos de Odoo.
    public string Database { get; set; } = "pos";
    // Secreto: se entrega por user-secrets o variables de entorno, nunca en Git.
    public string ApiKey { get; set; } = "";
    // Id de la configuración del punto de venta en Odoo.
    public int PosConfigId { get; set; }
    // Tiempo máximo de espera de una llamada a Odoo.
    public int TimeoutSeconds { get; set; } = 15;
}

// Cliente delgado de la API externa JSON-2 de Odoo:
//   POST {BaseUrl}/json/2/{model}/{method}  con los argumentos con nombre en JSON.
// Traduce los problemas de transporte en excepciones de Application, de modo que los
// casos de uso nunca ven tipos de HttpClient.
public sealed class OdooJson2Client(HttpClient http, IOptions<OdooOptions> options, ILogger<OdooJson2Client> logger)
{
    readonly OdooOptions _options = options.Value;

    // Llama a un método de un modelo de Odoo y devuelve el JSON de la respuesta.
    public async Task<JsonNode?> CallAsync(string model, string method, object arguments, CancellationToken ct)
    {
        // Se serializa de antemano (no con JsonContent): el servidor HTTP de Odoo ignora
        // los cuerpos "chunked", así que la solicitud debe llevar Content-Length.
        string json = JsonSerializer.Serialize(arguments, JsonOptions);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"json/2/{model}/{method}")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        // La API key va solo en el servidor y se envía como Bearer; la base se indica en una cabecera.
        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", _options.ApiKey);
        request.Headers.Add("X-Odoo-Database", _options.Database);
        logger.LogDebug("Odoo {Model}.{Method} <- {Body}", model, method, json);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            // No se pudo conectar: Odoo caído o inalcanzable.
            logger.LogWarning(ex, "Odoo unreachable calling {Model}.{Method}", model, method);
            throw new ExternalServiceUnavailableException("No se pudo comunicar con Odoo.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Se agotó el tiempo de espera (no fue una cancelación del usuario).
            logger.LogWarning(ex, "Odoo timeout calling {Model}.{Method}", model, method);
            throw new ExternalServiceUnavailableException("Odoo no respondió a tiempo.", ex);
        }

        using (response)
        {
            string body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode)
                return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body);

            logger.LogWarning("Odoo {Status} calling {Model}.{Method}: {Body}",
                (int)response.StatusCode, model, method, Truncate(body));

            // Los errores de puerta de enlace significan que la solicitud pudo no procesarse:
            // el resultado es desconocido, no un rechazo.
            if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable
                or HttpStatusCode.GatewayTimeout)
                throw new ExternalServiceUnavailableException("Odoo no está disponible en este momento.");

            // Credenciales de integración incorrectas o sin permiso.
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new ExternalServiceRejectedException(
                    "Odoo rechazó las credenciales de integración. Revise la API key y los permisos del usuario.");

            throw new ExternalServiceRejectedException($"Odoo rechazó la operación: {ExtractMessage(body)}");
        }
    }

    // Comprueba el usuario y la contraseña de una persona con Odoo (autenticación de
    // sesión JSON-RPC; JSON-2 solo acepta API keys). Devuelve el id del usuario de Odoo,
    // o null cuando las credenciales son incorrectas. No se guarda ninguna sesión: el
    // HttpClient está configurado sin cookies.
    public async Task<int?> AuthenticateAsync(string login, string password, CancellationToken ct)
    {
        string json = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            @params = new { db = _options.Database, login, password }
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "web/session/authenticate")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ExternalServiceUnavailableException("No se pudo comunicar con Odoo.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ExternalServiceUnavailableException("Odoo no respondió a tiempo.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new ExternalServiceUnavailableException("Odoo no está disponible en este momento.");

            var body = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));
            var error = body?["error"];
            if (error is not null)
            {
                // "AccessDenied" significa usuario o contraseña incorrectos: no es un fallo técnico.
                if (error["data"]?["name"]?.GetValue<string>() == "odoo.exceptions.AccessDenied")
                    return null;
                logger.LogWarning("Odoo authentication error: {Error}", Truncate(error.ToJsonString()));
                throw new ExternalServiceRejectedException("Odoo no pudo validar el usuario.");
            }

            return body?["result"]?["uid"] is JsonValue uid && uid.TryGetValue<int>(out int id) ? id : null;
        }
    }

    // Opciones de serialización JSON (sin cambiar los nombres de las propiedades).
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = null
    };

    // Extrae el mensaje de error del cuerpo de Odoo; si no es JSON, devuelve el texto recortado.
    static string ExtractMessage(string body)
    {
        try
        {
            return JsonNode.Parse(body)?["message"]?.GetValue<string>() ?? Truncate(body);
        }
        catch (JsonException)
        {
            return Truncate(body);
        }
    }

    // Recorta un texto largo a 400 caracteres para no llenar el log.
    static string Truncate(string text) => text.Length <= 400 ? text : text[..400] + "…";
}
