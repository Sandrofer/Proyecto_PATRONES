namespace Pos.Domain.Catalog;

// Configuración de la compañía en Odoo "tax_calculation_rounding_method".
public enum TaxRoundingMode
{
    // round_per_line: el impuesto de cada línea se redondea y luego se suman.
    PerLine,
    // round_globally: los impuestos se suman sin redondear y se redondea una sola vez.
    Global
}
