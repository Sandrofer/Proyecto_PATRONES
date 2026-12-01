namespace Pos.Domain.Discounts;

// El operador escribe un porcentaje, limitado por el máximo autorizado.
public sealed class ManualPercentageDiscountPolicy(decimal maxPercent) : IDiscountPolicy
{
    public const string PolicyCode = "MANUAL";
    public string Code => PolicyCode;
    public string Description => $"Descuento manual (máximo {maxPercent:0.##} %)";
    public bool RequiresPercent => true;
    public decimal? MaxPercent => maxPercent;

    // Rechaza si falta el porcentaje, si es cero o negativo, si tiene más de
    // 2 decimales o si supera el máximo autorizado.
    public DiscountDecision Evaluate(DiscountContext context)
    {
        if (context.RequestedPercent is not { } percent)
            return DiscountDecision.Reject("Indique el porcentaje del descuento manual.");
        if (percent <= 0)
            return DiscountDecision.Reject("El porcentaje de descuento debe ser mayor que cero.");
        if (decimal.Round(percent, 2) != percent)
            return DiscountDecision.Reject("El porcentaje de descuento admite como máximo 2 decimales.");
        if (percent > maxPercent)
            return DiscountDecision.Reject(
                $"El descuento de {percent:0.##} % no está autorizado: el máximo permitido es {maxPercent:0.##} %.");

        return DiscountDecision.Approve(percent);
    }
}
