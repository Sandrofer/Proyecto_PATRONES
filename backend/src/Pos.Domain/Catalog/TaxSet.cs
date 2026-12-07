namespace Pos.Domain.Catalog;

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
