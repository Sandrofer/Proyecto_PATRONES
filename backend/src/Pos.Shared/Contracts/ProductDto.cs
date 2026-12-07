namespace Pos.Shared;

// Producto que ve el navegador: precio, IVA, stock disponible e imagen.
public sealed record ProductDto(
    int Id,
    string Name,
    string? Code,
    decimal UnitPrice,
    decimal TaxPercent,
    bool TaxIncludedInPrice,
    decimal? QuantityAvailable,
    string? ImageDataUrl);
