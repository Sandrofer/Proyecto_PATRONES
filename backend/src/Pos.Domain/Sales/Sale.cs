using Pos.Domain.Catalog;
using Pos.Domain.Customers;
using Pos.Domain.Discounts;

namespace Pos.Domain.Sales;

// Estados posibles de una venta: se está armando o ya fue confirmada.
public enum SaleStatus
{
    InPreparation,
    Confirmed
}

// Raíz del agregado de una venta del POS. Protege las reglas de negocio RN-01,
// RN-02, RN-04, RN-05 y RN-06; nada desde afuera puede modificar sus líneas directamente.
public sealed class Sale
{
    // Máximo de unidades de un mismo producto en una venta.
    public const int MaxQuantityPerLine = 999;
    // Máximo de productos distintos en una venta.
    public const int MaxLines = 50;

    // Líneas de la venta; solo se modifican desde los métodos de esta clase.
    readonly List<SaleLine> _lines = [];

    // Crea una venta nueva. Exige una referencia única (no vacía) y el modo de
    // redondeo de impuestos de la compañía en Odoo.
    public Sale(Guid reference, TaxRoundingMode taxRounding = TaxRoundingMode.PerLine)
    {
        if (reference == Guid.Empty)
            throw new DomainException("La venta necesita una referencia única.");
        Reference = reference;
        TaxRounding = taxRounding;
    }

    // Mismo redondeo que la compañía de Odoo, para que nuestro total coincida con el de Odoo al centavo.
    public TaxRoundingMode TaxRounding { get; }

    // Referencia única de la operación; también es el uuid de la orden en Odoo,
    // lo que permite detectar solicitudes repetidas (RN-08).
    public Guid Reference { get; }
    // Estado actual: en preparación o confirmada.
    public SaleStatus Status { get; private set; } = SaleStatus.InPreparation;
    // Porcentaje de descuento aprobado (0 si no hay descuento).
    public decimal DiscountPercent { get; private set; }
    // Código de la política de descuento aplicada (null si aún no se aplica ninguna).
    public string? DiscountPolicyCode { get; private set; }
    // Líneas de la venta, solo de lectura para quien las consulta.
    public IReadOnlyList<SaleLine> Lines => _lines;
    // null = consumidor final.
    public Customer? Customer { get; private set; }

    // Agrega un producto a la venta (o suma la cantidad si ya estaba) validando
    // disponibilidad, cantidad entera, tope por línea, tope de líneas y stock.
    public void AddProduct(CatalogProduct product, decimal quantity)
    {
        EnsureInPreparation();
        ArgumentNullException.ThrowIfNull(product);

        if (!product.AvailableInPos)
            throw new DomainException($"El producto '{product.Name}' no está habilitado para la venta en el POS.");
        if (quantity <= 0)
            throw new DomainException($"La cantidad de '{product.Name}' debe ser mayor que cero.");
        // RN-11: los productos se venden por unidad, así que las cantidades son enteras.
        if (quantity != decimal.Truncate(quantity))
            throw new DomainException($"La cantidad de '{product.Name}' debe ser un número entero.");

        // Si el producto ya está en la venta, se suma la cantidad a la línea existente.
        var existing = _lines.FirstOrDefault(l => l.Product.Id == product.Id);
        decimal total = quantity + (existing?.Quantity ?? 0);

        if (total > MaxQuantityPerLine)
            throw new DomainException($"La cantidad de '{product.Name}' no puede superar {MaxQuantityPerLine} unidades por venta.");
        if (existing is null && _lines.Count >= MaxLines)
            throw new DomainException($"Una venta admite como máximo {MaxLines} productos distintos.");

        // RN-09: un producto con inventario no se puede vender por encima del stock que informa Odoo.
        // (QuantityAvailable es null para servicios/consumibles sin control de stock.)
        if (product.QuantityAvailable is decimal available && total > available)
            throw new DomainException(available <= 0
                ? $"'{product.Name}' está agotado."
                : $"Stock insuficiente de '{product.Name}': se piden {total:0.##} y hay {available:0.##}.");

        // Se reemplaza la línea existente por una nueva con la cantidad total.
        if (existing is not null)
        {
            _lines.Remove(existing);
            quantity = total;
        }

        _lines.Add(new SaleLine(product, quantity));
    }

    // RN-10: el cliente es opcional (consumidor final) pero, si se indica,
    // debe tener cédula y nombre válidos (los valida Customer.Create).
    public void AssignCustomer(Customer? customer)
    {
        EnsureInPreparation();
        if (DiscountPolicyCode is not null)
            throw new DomainException("Asigne el cliente antes de aplicar el descuento.");
        Customer = customer;
    }

    // RN-04: el descuento lo decide una política (Strategy); la venta solo
    // acepta decisiones aprobadas.
    public void ApplyDiscount(IDiscountPolicy policy, decimal? requestedPercent)
    {
        EnsureInPreparation();
        ArgumentNullException.ThrowIfNull(policy);

        // La política evalúa con el monto antes de descuento y si hay cliente identificado.
        var decision = policy.Evaluate(new DiscountContext(CalculateTotals(0m).AmountTotal, requestedPercent,
            HasIdentifiedCustomer: Customer is not null));
        if (!decision.IsApproved)
            throw new DomainException(decision.RejectionReason!);

        DiscountPercent = decision.Percent;
        DiscountPolicyCode = policy.Code;
    }

    // RN-01 y RN-05: una venta vacía o inconsistente no se puede confirmar.
    public void Confirm()
    {
        EnsureInPreparation();
        if (_lines.Count == 0)
            throw new DomainException("La venta debe contener al menos un producto.");
        if (CalculateTotals().AmountTotal < 0)
            throw new DomainException("El total de la venta no puede ser negativo.");

        Status = SaleStatus.Confirmed;
    }

    // Totales de la venta con el descuento ya aprobado.
    public SaleTotals CalculateTotals() => CalculateTotals(DiscountPercent);

    // Calcula los totales con un porcentaje de descuento dado: suma los subtotales
    // de cada línea y el impuesto según el modo de redondeo (global o por línea).
    SaleTotals CalculateTotals(decimal discountPercent)
    {
        var lines = _lines.Select(l => l.Calculate(discountPercent)).ToList();
        decimal untaxed = lines.Sum(l => l.SubtotalWithoutTax);
        decimal tax = TaxRounding == TaxRoundingMode.Global
            ? Money.Round(lines.Sum(l => l.ExactTax))
            : lines.Sum(l => Money.Round(l.ExactTax));

        return new SaleTotals(lines, untaxed, tax, untaxed + tax);
    }

    // RN-06: una venta confirmada ya no se edita como si estuviera en preparación.
    void EnsureInPreparation()
    {
        if (Status != SaleStatus.InPreparation)
            throw new DomainException("La venta ya fue confirmada y no puede modificarse.");
    }
}

// Resultado del cálculo de una venta: detalle por línea, subtotal sin IVA, IVA y total.
public sealed record SaleTotals(
    IReadOnlyList<SaleLineAmounts> Lines,
    decimal AmountUntaxed,
    decimal AmountTax,
    decimal AmountTotal);
