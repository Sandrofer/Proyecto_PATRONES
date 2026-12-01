using Pos.Shared;

namespace Pos.Application.Status;

// Puerto de entrada: caso de uso "consultar el estado del sistema".
public interface IGetSystemStatusInputPort
{
    Task<SystemStatusDto> HandleAsync(CancellationToken ct);
}
