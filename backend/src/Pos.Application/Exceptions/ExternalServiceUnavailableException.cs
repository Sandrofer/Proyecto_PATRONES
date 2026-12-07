namespace Pos.Application;

// No se pudo contactar a Odoo o no respondió a tiempo. En las escrituras el
// resultado es desconocido: quien lo reciba no debe asumir éxito ni fallo.
public sealed class ExternalServiceUnavailableException(string message, Exception? inner = null)
    : Exception(message, inner);
