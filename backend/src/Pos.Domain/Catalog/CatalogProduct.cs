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
