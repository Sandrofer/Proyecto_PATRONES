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

// Único lugar donde el frontend sabe si puede cobrar. Lo alimenta cada
// respuesta de la API (HttpPosApi informa de inmediato los 503 y los fallos de red)
// y el chequeo periódico de estado; las pantallas se suscriben a Changed.
public sealed class ConnectivityState
{
    public ConnectionStatus Status { get; private set; } = ConnectionStatus.Unknown;
    public string? Message { get; private set; }
    public string? SessionName { get; private set; }
    // Cuándo fue el último chequeo.
    public DateTime? LastCheckUtc { get; private set; }
    // Desde cuándo está caída la conexión (null si no lo está).
    public DateTime? DownSinceUtc { get; private set; }

    // Se activa cuando la conexión vuelve tras un fallo (la pantalla lo apaga).
    public bool JustRecovered { get; private set; }

    // Evento que avisa a las pantallas cuando el estado cambia.
    public event Action? Changed;

    public bool IsDown => Status is ConnectionStatus.OdooDown or ConnectionStatus.ApiDown;
    // Se puede cobrar cuando todo está en línea o aún no se sabe el estado.
    public bool CanCharge => Status is ConnectionStatus.Online or ConnectionStatus.Unknown;

    // Motivo que se muestra en el botón Cobrar deshabilitado, o null.
    public string? ChargeBlockedReason => Status switch
    {
        ConnectionStatus.OdooDown => "Odoo no está disponible: el cobro se habilitará cuando vuelva.",
        ConnectionStatus.ApiDown => "Sin conexión con el servidor del POS.",
        ConnectionStatus.NoSession => "No hay una sesión de caja abierta en Odoo.",
        _ => null
    };

    // Aplica el resultado del chequeo periódico de estado de la API.
    public void Apply(SystemStatusDto status) =>
        Set(!status.OdooAvailable ? ConnectionStatus.OdooDown
            : !status.SessionOpen ? ConnectionStatus.NoSession
            : ConnectionStatus.Online,
            status.Message, status.SessionName);

    // Se llama con cada respuesta de la API. statusCode null = la solicitud no llegó
    // a la API. touchesOdoo = el endpoint necesitó a Odoo, así que un éxito prueba que está arriba.
    public void Observe(int? statusCode, bool failed, bool touchesOdoo)
    {
        if (failed && statusCode is null)
            Set(ConnectionStatus.ApiDown, "No se pudo conectar con el servidor del POS (API).", SessionName);
        else if (statusCode == 503)
            Set(ConnectionStatus.OdooDown, "Odoo no está disponible en este momento.", SessionName);
        else if (!failed && touchesOdoo && IsDown)
            Set(ConnectionStatus.Online, "Odoo conectado.", SessionName);
        else if (!failed && Status == ConnectionStatus.ApiDown)
            Set(ConnectionStatus.Unknown, null, SessionName);
    }

    // El cajero cierra el aviso de "conexión restablecida".
    public void AcknowledgeRecovery()
    {
        JustRecovered = false;
        Changed?.Invoke();
    }

    // Guarda el nuevo estado, lleva la cuenta de cuándo se cayó y avisa a las pantallas si algo cambió.
    void Set(ConnectionStatus status, string? message, string? sessionName)
    {
        bool wasDown = IsDown;
        LastCheckUtc = DateTime.UtcNow;
        if (status is ConnectionStatus.OdooDown or ConnectionStatus.ApiDown)
            DownSinceUtc ??= DateTime.UtcNow;
        else
            DownSinceUtc = null;
        if (wasDown && status == ConnectionStatus.Online)
            JustRecovered = true;

        bool changed = status != Status || message != Message || sessionName != SessionName;
        Status = status;
        Message = message;
        SessionName = sessionName;
        if (changed || wasDown)
            Changed?.Invoke();
    }
}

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
