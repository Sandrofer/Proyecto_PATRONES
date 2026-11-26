namespace Pos.Domain;

// Se violó una regla de negocio. El mensaje está pensado para el operador (cajero).
public sealed class DomainException(string message) : Exception(message);
