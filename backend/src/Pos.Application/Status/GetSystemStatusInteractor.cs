using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Application.Status;

// Puerto de entrada: caso de uso "consultar el estado del sistema".
public interface IGetSystemStatusInputPort
{
    Task<SystemStatusDto> HandleAsync(CancellationToken ct);
}

// Le dice al navegador si Odoo responde y si la sesión de caja está abierta,
// para que el POS avise y bloquee el cobro antes de que el cajero lo intente
// (RN-07: nunca un éxito falso). No lanza excepciones por fallos de Odoo:
// "Odoo está caído" es una respuesta válida, no un error de este endpoint.
public sealed class GetSystemStatusInteractor(IPosGateway gateway) : IGetSystemStatusInputPort
{
    public async Task<SystemStatusDto> HandleAsync(CancellationToken ct)
    {
        try
        {
            // Odoo responde: se informa si hay sesión abierta o no.
            var session = await gateway.GetActiveSessionAsync(ct);
            return session is { IsOpen: true }
                ? new SystemStatusDto(true, true, session.Name, "Odoo conectado.", DateTime.UtcNow)
                : new SystemStatusDto(true, false, null,
                    "Odoo responde, pero no hay una sesión de caja abierta. Ábrala en Odoo (Punto de venta → Abrir caja).",
                    DateTime.UtcNow);
        }
        catch (ExternalServiceUnavailableException ex)
        {
            // Odoo no responde o está caído.
            return new SystemStatusDto(false, false, null, ex.Message, DateTime.UtcNow);
        }
        catch (ExternalServiceRejectedException)
        {
            // Odoo respondió pero rechazó las credenciales de la API.
            return new SystemStatusDto(false, false, null,
                "Odoo rechazó la conexión de la API (revise la API key del usuario de integración).", DateTime.UtcNow);
        }
    }
}
