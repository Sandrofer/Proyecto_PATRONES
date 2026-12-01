using Pos.Domain.Discounts;

namespace Pos.Application.Discounts;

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
