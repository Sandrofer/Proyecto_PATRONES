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
