namespace Pos.Shared;

// Método de pago de la sesión; IsCash indica si es efectivo.
public sealed record PaymentMethodDto(int Id, string Name, bool IsCash);
