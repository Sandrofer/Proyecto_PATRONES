namespace Pos.Application.Ports;

// Método de pago configurado en la sesión; IsCash indica si es efectivo.
public sealed record PaymentMethod(int Id, string Name, bool IsCash);
