namespace Pos.Domain.Discounts;

// Resultado de evaluar una política: aprobado con un porcentaje, o rechazado con un motivo.
public sealed record DiscountDecision(bool IsApproved, decimal Percent, string? RejectionReason)
{
    public static DiscountDecision Approve(decimal percent) => new(true, percent, null);
    public static DiscountDecision Reject(string reason) => new(false, 0m, reason);
}
