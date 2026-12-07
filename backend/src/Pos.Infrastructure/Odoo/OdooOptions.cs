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
