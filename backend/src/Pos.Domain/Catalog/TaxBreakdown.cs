namespace Pos.Domain.Catalog;

// El subtotal sin IVA ya está redondeado a la moneda; ExactTax todavía no, porque
// el redondeo depende de la configuración de la compañía (ver TaxRoundingMode).
public sealed record TaxBreakdown(decimal Untaxed, decimal ExactTax)
{
    // IVA redondeado a centavos.
    public decimal RoundedTax => Money.Round(ExactTax);
    // Subtotal más IVA redondeado.
    public decimal Total => Untaxed + RoundedTax;
}
