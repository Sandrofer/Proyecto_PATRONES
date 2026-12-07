namespace Pos.Domain.Discounts;

public sealed class SeniorDiscountPolicy (decimal minimumAmount, decimal percent): IDiscountPolicy
{
    public const string PolicyCode = "SENIOR";
    public string Code => PolicyCode;
    public string Description => $"Tercera edad ({percent:0.##} %, requiere cédula y un consumo mínimo de {minimumAmount:0.00})";
    public bool RequiresPercent => false;
    public decimal? MaxPercent => percent;
    public decimal? MinimumAmount => minimumAmount;

    public bool RequiresIdentifiedCustomer => true;

    // El adulto mayor debe estar identificado con su cédula: nunca como "consumidor final".

    public DiscountDecision Evaluate(DiscountContext context)
    {
        if (!context.HasIdentifiedCustomer)
            return DiscountDecision.Reject("El descuento de tercera edad requiere identificar al cliente con su cédula.");
        if (context.AmountBeforeDiscount < minimumAmount)
            return DiscountDecision.Reject($"El descuento de tercera edad requiere una compra mínima de {minimumAmount:0.00}.");

        return DiscountDecision.Approve(percent);
    }
}
