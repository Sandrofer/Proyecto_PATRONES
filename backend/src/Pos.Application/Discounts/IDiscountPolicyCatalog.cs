using Pos.Domain.Discounts;

namespace Pos.Application.Discounts;

// Catálogo de las políticas de descuento habilitadas.
public interface IDiscountPolicyCatalog
{
    // Todas las políticas registradas.
    IReadOnlyList<IDiscountPolicy> All { get; }
    // Busca una política por su código; sin código se asume "sin descuento".
    IDiscountPolicy? Find(string? code);
}
