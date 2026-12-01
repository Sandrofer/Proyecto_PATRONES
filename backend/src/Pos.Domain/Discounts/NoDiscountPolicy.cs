namespace Pos.Domain.Discounts;

// Política "sin descuento": siempre aprueba 0 %.
public sealed class NoDiscountPolicy : IDiscountPolicy
{
    public const string PolicyCode = "NONE";
    public string Code => PolicyCode;
    public string Description => "Sin descuento";
    public bool RequiresPercent => false;
    public decimal? MaxPercent => null;

    public DiscountDecision Evaluate(DiscountContext context) => DiscountDecision.Approve(0m);
}
