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
