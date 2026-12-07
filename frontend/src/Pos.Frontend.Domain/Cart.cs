namespace Pos.Frontend.Domain;

// Carrito de una venta en preparación. C# puro: sin Blazor ni HTTP (RNF-02).
// El total es provisional; la API lo recalcula con los datos de Odoo.
public sealed class Cart
{
    // Mismos límites que la API (una venta es de mostrador, no un pedido al por mayor).
    public const int MaxQuantityPerLine = 999;
    public const int MaxLines = 50;
    public const int MaxTotalUnits = 20;

    readonly List<CartLine> _lines = [];

    public IReadOnlyList<CartLine> Lines => _lines;
    public bool IsEmpty => _lines.Count == 0;

    // Evento que avisa a la pantalla cuando el carrito cambia.
    public event Action? Changed;

    // Agrega un producto (o suma cantidad si ya estaba) validando cantidad, tope de líneas y stock.
    public void Add(CartProduct product, decimal quantity = 1)
    {
        EnsureValidQuantity(quantity);
        int index = _lines.FindIndex(l => l.Product.Id == product.Id);
        if (index < 0 && _lines.Count >= MaxLines)
            throw new InvalidOperationException($"Una venta admite como máximo {MaxLines} productos distintos.");
        EnsureValidQuantity(quantity + (index >= 0 ? _lines[index].Quantity : 0));
        EnsureStock(product, quantity + (index >= 0 ? _lines[index].Quantity : 0));

        decimal totalUnits = _lines.Sum(l => l.Quantity) + quantity;
        if (totalUnits > MaxTotalUnits)
            throw new InvalidOperationException($"Una venta admite como máximo {MaxTotalUnits} unidades en total.");

        if (index >= 0)
            _lines[index] = _lines[index] with { Quantity = _lines[index].Quantity + quantity };
        else
            _lines.Add(new CartLine(product, quantity));
        Changed?.Invoke();
    }

    // Cambia la cantidad de un producto que ya está en el carrito.
    public void SetQuantity(int productId, decimal quantity)
    {
        EnsureValidQuantity(quantity);
        int index = _lines.FindIndex(l => l.Product.Id == productId);
        if (index < 0)
            throw new InvalidOperationException("El producto no está en el carrito.");

        decimal totalUnits = _lines.Sum(l => l.Quantity) - _lines[index].Quantity + quantity;
        if (totalUnits > MaxTotalUnits)
            throw new InvalidOperationException($"Una venta admite como máximo {MaxTotalUnits} unidades en total.");

        EnsureStock(_lines[index].Product, quantity);
        _lines[index] = _lines[index] with { Quantity = quantity };
        Changed?.Invoke();
    }

    // Quita un producto del carrito.
    public void Remove(int productId)
    {
        if (_lines.RemoveAll(l => l.Product.Id == productId) > 0)
            Changed?.Invoke();
    }

    // Vacía el carrito.
    public void Clear()
    {
        _lines.Clear();
        Changed?.Invoke();
    }

    // Totales provisionales, aplicando el porcentaje de descuento indicado.
    public CartTotals CalculateTotals(decimal discountPercent = 0m)
    {
        decimal untaxed = 0, tax = 0;
        foreach (var line in _lines)
        {
            var t = CartLine.Taxes(line.Product, line.Product.UnitPrice * (1 - discountPercent / 100m) * line.Quantity);
            untaxed += t.Untaxed;
            tax += t.Tax;
        }
        return new CartTotals(untaxed, tax, untaxed + tax);
    }

    // Unidades que aún se pueden agregar (null si el producto no controla stock).
    public static decimal? RemainingStock(CartProduct product, decimal inCart) =>
        product.QuantityAvailable is decimal available ? available - inCart : null;

    // Misma regla que la API (RN-09); la API la comprueba de nuevo con el stock actualizado.
    static void EnsureStock(CartProduct product, decimal quantity)
    {
        if (product.QuantityAvailable is not decimal available || quantity <= available)
            return;
        throw new InvalidOperationException(available <= 0
            ? $"'{product.Name}' está agotado."
            : $"Solo hay {available:0.##} unidades de '{product.Name}'.");
    }

    // Los productos se venden por unidad (RN-11): números enteros mayores que cero.
    static void EnsureValidQuantity(decimal quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(null, "La cantidad debe ser mayor que cero.");
        if (quantity != decimal.Truncate(quantity))
            throw new ArgumentOutOfRangeException(null, "La cantidad debe ser un número entero.");
        if (quantity > MaxQuantityPerLine)
            throw new ArgumentOutOfRangeException(null, $"La cantidad no puede superar {MaxQuantityPerLine} unidades.");
    }
}
