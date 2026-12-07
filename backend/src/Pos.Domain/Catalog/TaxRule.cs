namespace Pos.Domain.Catalog;

// Impuesto porcentual configurado en Odoo (account.tax con amount_type = percent).
public sealed record TaxRule(int Id, decimal Percent, bool PriceIncluded);
