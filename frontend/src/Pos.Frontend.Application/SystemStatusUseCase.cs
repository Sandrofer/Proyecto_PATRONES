using Pos.Shared;

namespace Pos.Frontend.Application;

// Chequeo periódico: cada 20 s mientras todo va bien, cada 5 s mientras está caído.
public sealed class SystemStatusUseCase(IPosApi api, ConnectivityState state)
{
    public static readonly TimeSpan NormalInterval = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan DownInterval = TimeSpan.FromSeconds(5);

    // Tiempo de espera hasta el próximo chequeo, según el estado actual.
    public TimeSpan NextInterval => state.Status == ConnectionStatus.Online ? NormalInterval : DownInterval;

    // Consulta el estado a la API y lo aplica al estado de conexión.
    public async Task CheckAsync()
    {
        var result = await api.GetSystemStatusAsync();
        if (result.IsSuccess)
            state.Apply(result.Value!);
        // Los fallos ya fueron informados por HttpPosApi mediante Observe.
    }
}
