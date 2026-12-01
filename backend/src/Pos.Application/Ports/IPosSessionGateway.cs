using Pos.Domain.Catalog;

namespace Pos.Application.Ports;

// Puerto de salida: sesión de caja y configuración del punto de venta.
public interface IPosSessionGateway
{
    // Sesión de caja abierta del punto de venta (null si no hay).
    Task<PosSession?> GetActiveSessionAsync(CancellationToken ct);
    // Modo de redondeo de impuestos configurado en la compañía de Odoo.
    Task<TaxRoundingMode> GetTaxRoundingModeAsync(CancellationToken ct);
}
