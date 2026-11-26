namespace Pos.Domain.Catalog;

// Instantánea de un producto tal como lo informa Odoo. Los precios siempre vienen
// de Odoo, nunca del navegador (RN-03).
public sealed record CatalogProduct(
    int Id,
    string Name,
    string? Code,
    decimal UnitPrice,
    TaxSet Taxes,
    bool AvailableInPos,
    decimal? QuantityAvailable,
    string? ImageBase64 = null);

// Impuesto porcentual configurado en Odoo (account.tax con amount_type = percent).
public sealed record TaxRule(int Id, decimal Percent, bool PriceIncluded);

// El subtotal sin IVA ya está redondeado a la moneda; ExactTax todavía no, porque
// el redondeo depende de la configuración de la compañía (ver TaxRoundingMode).
public sealed record TaxBreakdown(decimal Untaxed, decimal ExactTax)
{
    // IVA redondeado a centavos.
    public decimal RoundedTax => Money.Round(ExactTax);
    // Subtotal más IVA redondeado.
    public decimal Total => Untaxed + RoundedTax;
}

// Configuración de la compañía en Odoo "tax_calculation_rounding_method".
public enum TaxRoundingMode
{
    // round_per_line: el impuesto de cada línea se redondea y luego se suman.
    PerLine,
    // round_globally: los impuestos se suman sin redondear y se redondea una sola vez.
    Global
}

// Utilidad de dinero: redondeo a 2 decimales (centavos), con el punto medio hacia arriba.
public static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}

// Conjunto de impuestos de un producto.
public sealed class TaxSet
{
    // Producto sin impuestos.
    public static readonly TaxSet None = new([]);

    public TaxSet(IEnumerable<TaxRule> rules) => Rules = rules.ToList();

    public IReadOnlyList<TaxRule> Rules { get; }

    // Suma de los porcentajes de todos los impuestos.
    public decimal TotalPercent => Rules.Sum(r => r.Percent);
    // Verdadero si alguno de los impuestos ya está incluido en el precio.
    public bool PriceIncluded => Rules.Any(r => r.PriceIncluded);

    // Aplica los impuestos a un monto (precio unitario x cantidad, ya con descuento).
    public TaxBreakdown Apply(decimal amount)
    {
        // Porcentaje de impuestos que ya vienen dentro del precio y los que se suman aparte.
        decimal includedPercent = Rules.Where(r => r.PriceIncluded).Sum(r => r.Percent);
        decimal excludedPercent = Rules.Where(r => !r.PriceIncluded).Sum(r => r.Percent);

        // Si el IVA está incluido, se extrae del precio para obtener el subtotal sin IVA.
        decimal untaxed = Money.Round(amount / (1 + includedPercent / 100m));
        decimal exactTax = untaxed * (includedPercent + excludedPercent) / 100m;
        return new TaxBreakdown(untaxed, exactTax);
    }
}
