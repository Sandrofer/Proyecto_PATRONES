namespace Pos.Domain.Discounts;

// Descuento fijo para estudiantes (el operador verifica el carné estudiantil).
public sealed class StudentDiscountPolicy(decimal percent) : IDiscountPolicy
{
    public const string PolicyCode = "STUDENT";
    public string Code => PolicyCode;
    public string Description => $"Estudiante ({percent:0.##} %, requiere cédula)";
    public bool RequiresPercent => false;
    public decimal? MaxPercent => percent;

    public bool RequiresIdentifiedCustomer => true;

    // El estudiante debe estar identificado con su cédula: nunca como "consumidor final".
    public DiscountDecision Evaluate(DiscountContext context) =>
        context.HasIdentifiedCustomer
            ? DiscountDecision.Approve(percent)
            : DiscountDecision.Reject("El descuento de estudiante requiere identificar al cliente con su cédula.");
}
