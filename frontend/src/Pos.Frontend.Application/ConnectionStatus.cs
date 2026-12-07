using Pos.Shared;

namespace Pos.Frontend.Application;

// Estado de la conexión del POS.
public enum ConnectionStatus
{
    Unknown,
    Online,
    // La API responde pero Odoo no (503 o chequeo de estado).
    OdooDown,
    // Odoo responde pero no hay una sesión de caja abierta.
    NoSession,
    // El navegador no puede alcanzar la API .NET en absoluto.
    ApiDown
}
