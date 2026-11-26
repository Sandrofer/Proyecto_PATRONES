namespace Pos.Domain.Discounts;

// Strategy: cada regla de descuento es una política intercambiable. Agregar una
// regla nueva significa agregar una clase, sin tocar Sale ni los casos de uso (RF-07).
public interface IDiscountPolicy
{
    // Código único de la política (p. ej. "MANUAL").
    string Code { get; }
    // Texto que se muestra al cajero.
    string Description { get; }
    // Indica si el cajero debe escribir un porcentaje.
    bool RequiresPercent { get; }
    // Porcentaje máximo que permite la política (null si no aplica).
    decimal? MaxPercent { get; }
    // Condiciones publicadas al navegador para que avise antes de llamar a la API.
    // Miembros con implementación por defecto: las políticas existentes no necesitan cambiar (RF-07).
    decimal? MinimumAmount => null;
    bool RequiresIdentifiedCustomer => false;
    // Evalúa si el descuento se aprueba o se rechaza con un motivo.
    DiscountDecision Evaluate(DiscountContext context);
}

// Datos con los que una política decide: monto antes de descuento, porcentaje pedido y si hay cliente identificado.
public sealed record DiscountContext(decimal AmountBeforeDiscount, decimal? RequestedPercent,
    bool HasIdentifiedCustomer = false);

// Resultado de evaluar una política: aprobado con un porcentaje, o rechazado con un motivo.
public sealed record DiscountDecision(bool IsApproved, decimal Percent, string? RejectionReason)
{
    public static DiscountDecision Approve(decimal percent) => new(true, percent, null);
    public static DiscountDecision Reject(string reason) => new(false, 0m, reason);
}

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
