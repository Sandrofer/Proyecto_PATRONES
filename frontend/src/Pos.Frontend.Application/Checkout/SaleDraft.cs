using Pos.Frontend.Domain;
using Pos.Shared;

namespace Pos.Frontend.Application;

// La venta que se está preparando: lo que el cajero ha elegido y sus importes provisionales.
// No valida ni envía nada; de eso se encargan las reglas y el caso de uso de cobro.
public sealed class SaleDraft
{
    public const string NoDiscount = "NONE";

    public Cart Cart { get; } = new();
    // Código de la política de descuento elegida.
    public string DiscountPolicyCode { get; set; } = NoDiscount;
    public decimal? DiscountPercent { get; set; }
    // Efectivo entregado por el cliente. Null = no se ha escrito un monto.
    // Escribir un monto (o borrarlo) anula la elección de "Exacto".
    public decimal? AmountTendered
    {
        get => _amountTendered;
        set
        {
            _amountTendered = value;
            PaysExactAmount = false;
        }
    }
    decimal? _amountTendered;

    // El cajero indicó con "Exacto" que el cliente paga justo el total, sin vuelto.
    public bool PaysExactAmount { get; private set; }

    public void ChooseExactAmount()
    {
        AmountTendered = null;
        PaysExactAmount = true;
    }

    // Cliente: CustomerRequired = "Con cédula" seleccionado; si no, consumidor final.
    public bool CustomerRequired { get; set; }
    public string CustomerIdentification { get; set; } = "";
    public string CustomerName { get; set; } = "";
    // Hay datos de cliente escritos (cédula o nombre).
    public bool HasCustomer => !string.IsNullOrWhiteSpace(CustomerIdentification) || !string.IsNullOrWhiteSpace(CustomerName);

    // Políticas publicadas por la API, con sus condiciones (monto mínimo,
    // cliente identificado, porcentaje máximo). No cambian entre una venta y otra.
    public IReadOnlyList<DiscountPolicyDto> Policies { get; set; } = [];
    public DiscountPolicyDto? SelectedPolicy =>
        Policies.FirstOrDefault(p => string.Equals(p.Code, DiscountPolicyCode, StringComparison.OrdinalIgnoreCase));

    // Porcentaje usado para el total provisional: solo cuando el descuento es válido.
    public decimal ProvisionalDiscountPercent => DiscountRules.AppliedPercent(this);
    // Total a cobrar con el descuento que eligió el cajero (si es válido).
    public decimal AmountDue => Cart.CalculateTotals(ProvisionalDiscountPercent).Total;
    // Vuelto que se debe devolver al cliente.
    public decimal Change => CashTender.Change(AmountDue, AmountTendered);

    // Arma la solicitud que se envía a la API: solo ids y cantidades, nunca precios.
    // Sin monto, la API cobra el total exacto que ella misma calcula.
    public SaleRequest ToRequest(int paymentMethodId) => new(
        Cart.Lines.Select(l => new SaleLineRequest(l.Product.Id, l.Quantity)).ToList(),
        DiscountPolicyCode,
        DiscountPercent,
        paymentMethodId,
        HasCustomer ? new SaleCustomerRequest(CustomerIdentification.Trim(), CustomerName.Trim()) : null,
        AmountTendered);

    // Deja la venta vacía para empezar otra.
    public void Clear()
    {
        Cart.Clear();
        DiscountPolicyCode = NoDiscount;
        DiscountPercent = null;
        AmountTendered = null;
        CustomerIdentification = "";
        CustomerName = "";
        CustomerRequired = false;
    }
}
