using Pos.Application.Discounts;
using Pos.Application.Ports;
using Pos.Domain;
using Pos.Domain.Customers;
using Pos.Domain.Sales;
using Pos.Shared;

namespace Pos.Application.Sales;

// Construye el agregado Sale a partir de una solicitud usando precios y disponibilidad
// leídos de Odoo. Lo comparten los casos de uso de cotizar y de registrar, para que
// ambos apliquen exactamente las mismas reglas.
public sealed class SaleBuilder(ICatalogGateway catalog, IPosSessionGateway posSettings, IDiscountPolicyCatalog discountPolicies)
{
    public async Task<Sale> BuildAsync(Guid reference, SaleRequest request, CancellationToken ct)
    {
        // Primero se valida la forma de la solicitud, sin llamar a Odoo.
        ValidateShape(request);

        // Se leen de Odoo los productos pedidos (precios e impuestos reales) y el redondeo de impuestos.
        var productIds = request.Lines.Select(l => l.ProductId).Distinct().ToList();
        var products = (await catalog.GetProductsAsync(productIds, ct)).ToDictionary(p => p.Id);
        var taxRounding = await posSettings.GetTaxRoundingModeAsync(ct);

        // Si algún producto no existe en Odoo, la venta se rechaza.
        var missing = productIds.Where(id => !products.ContainsKey(id)).ToList();
        if (missing.Count > 0)
            throw ValidationException.For("lines",
                $"Los productos {string.Join(", ", missing)} no existen o no están disponibles en Odoo.");

        try
        {
            // Se arma la venta: cliente, productos y, al final, el descuento.
            var sale = new Sale(reference, taxRounding);
            sale.AssignCustomer(BuildCustomer(request.Customer));
            foreach (var line in request.Lines)
                sale.AddProduct(products[line.ProductId], line.Quantity);

            var policy = discountPolicies.Find(request.DiscountPolicyCode)
                ?? throw ValidationException.For("discountPolicyCode",
                    $"La política de descuento '{request.DiscountPolicyCode}' no está habilitada.");
            sale.ApplyDiscount(policy, request.DiscountPercent);

            return sale;
        }
        catch (DomainException ex)
        {
            // Las reglas de negocio violadas se informan como error de validación (400).
            throw ValidationException.For("sale", ex.Message);
        }
    }

    // Crea el cliente de la venta; null significa consumidor final.
    static Customer? BuildCustomer(SaleCustomerRequest? customer)
    {
        if (customer is null)
            return null;
        try
        {
            return Customer.Create(customer.Identification, customer.Name);
        }
        catch (DomainException ex)
        {
            throw ValidationException.For("customer", ex.Message);
        }
    }

    // RN-01 y RN-02 se comprueban sobre los datos crudos antes de llamar a Odoo:
    // al menos un producto, cantidades enteras mayores que cero y ids válidos.
    static void ValidateShape(SaleRequest? request)
    {
        if (request?.Lines is null || request.Lines.Count == 0)
            throw ValidationException.For("lines", "La venta debe contener al menos un producto.");

        if (request.Lines.Count > Sale.MaxLines)
            throw ValidationException.For("lines", $"Una venta admite como máximo {Sale.MaxLines} productos distintos.");

        // Se reúnen los errores de todas las líneas para informarlos juntos.
        var errors = new Dictionary<string, string[]>();
        for (int i = 0; i < request.Lines.Count; i++)
        {
            decimal qty = request.Lines[i].Quantity;
            if (qty <= 0)
                errors[$"lines[{i}].quantity"] = ["La cantidad debe ser mayor que cero."];
            else if (qty != decimal.Truncate(qty))
                errors[$"lines[{i}].quantity"] = ["La cantidad debe ser un número entero."];
            else if (qty > Sale.MaxQuantityPerLine)
                errors[$"lines[{i}].quantity"] = [$"La cantidad no puede superar {Sale.MaxQuantityPerLine} unidades."];
            if (request.Lines[i].ProductId <= 0)
                errors[$"lines[{i}].productId"] = ["El producto no es válido."];
        }
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
