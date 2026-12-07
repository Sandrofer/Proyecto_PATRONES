namespace Pos.Application;

// El recurso pedido no existe (404).
public sealed class NotFoundException(string message) : Exception(message);
