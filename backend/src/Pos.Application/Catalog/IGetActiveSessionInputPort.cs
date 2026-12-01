using Pos.Shared;

namespace Pos.Application.Catalog;

// Puerto de entrada: caso de uso "consultar la sesión de caja activa".
public interface IGetActiveSessionInputPort
{
    Task<PosSessionDto> HandleAsync(CancellationToken ct);
}
