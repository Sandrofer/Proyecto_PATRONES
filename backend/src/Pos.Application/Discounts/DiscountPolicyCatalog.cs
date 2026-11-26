using Pos.Domain.Discounts;
using Pos.Shared;

namespace Pos.Application.Discounts;

// Catálogo de las políticas de descuento habilitadas.
public interface IDiscountPolicyCatalog
{
    // Todas las políticas registradas.
    IReadOnlyList<IDiscountPolicy> All { get; }
    // Busca una política por su código; sin código se asume "sin descuento".
    IDiscountPolicy? Find(string? code);
}

// Recibe todas las políticas registradas desde el contenedor de dependencias.
// Una política nueva solo necesita registrarse; esta clase no cambia (Abierto/Cerrado).
public sealed class DiscountPolicyCatalog(IEnumerable<IDiscountPolicy> policies) : IDiscountPolicyCatalog
{
    readonly IReadOnlyList<IDiscountPolicy> _policies = policies.ToList();

    public IReadOnlyList<IDiscountPolicy> All => _policies;

    // La comparación ignora mayúsculas y minúsculas; un código vacío equivale a "NONE".
    public IDiscountPolicy? Find(string? code) =>
        _policies.FirstOrDefault(p => string.Equals(
            p.Code, string.IsNullOrWhiteSpace(code) ? NoDiscountPolicy.PolicyCode : code,
            StringComparison.OrdinalIgnoreCase));
}

// Puerto de entrada: caso de uso "listar las políticas de descuento".
public interface IGetDiscountPoliciesInputPort
{
    IReadOnlyList<DiscountPolicyDto> Handle();
}

// Publica las políticas al navegador para que arme la lista de descuentos.
public sealed class GetDiscountPoliciesInteractor(IDiscountPolicyCatalog catalog) : IGetDiscountPoliciesInputPort
{
    public IReadOnlyList<DiscountPolicyDto> Handle() =>
        catalog.All.Select(p => new DiscountPolicyDto(
            p.Code, p.Description, p.RequiresPercent, p.MaxPercent, p.MinimumAmount, p.RequiresIdentifiedCustomer)).ToList();
}
