using Pos.Application.Ports;
using Pos.Shared;

namespace Pos.Application.Catalog;

// Devuelve la sesión de caja abierta con sus métodos de pago, o 404 si no hay.
public sealed class GetActiveSessionInteractor(IPosSessionGateway sessions) : IGetActiveSessionInputPort
{
    public async Task<PosSessionDto> HandleAsync(CancellationToken ct)
    {
        var session = await sessions.GetActiveSessionAsync(ct);
        if (session is null || !session.IsOpen)
            throw new NotFoundException("No hay una sesión POS abierta en Odoo.");

        return new PosSessionDto(session.Id, session.Name, session.State, session.ConfigId, session.ConfigName,
            session.PaymentMethods.Select(m => new PaymentMethodDto(m.Id, m.Name, m.IsCash)).ToList());
    }
}
