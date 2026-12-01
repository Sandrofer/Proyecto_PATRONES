namespace Pos.Domain.Discounts;

// Descuento automático cuando la compra alcanza un monto mínimo.
public sealed class VolumeDiscountPolicy(decimal minimumAmount, decimal percent) : IDiscountPolicy
{
    public const string PolicyCode = "VOLUME";
    public string Code => PolicyCode;
    public string Description => $"{percent:0.##} % por compras desde {minimumAmount:0.00}";
    public bool RequiresPercent => false;
    public decimal? MaxPercent => percent;
    public decimal? MinimumAmount => minimumAmount;

    public DiscountDecision Evaluate(DiscountContext context) =>
        context.AmountBeforeDiscount >= minimumAmount
            ? DiscountDecision.Approve(percent)
            : DiscountDecision.Reject(
                $"El descuento por volumen requiere una compra mínima de {minimumAmount:0.00} " +
                $"(total actual {context.AmountBeforeDiscount:0.00}).");
}
