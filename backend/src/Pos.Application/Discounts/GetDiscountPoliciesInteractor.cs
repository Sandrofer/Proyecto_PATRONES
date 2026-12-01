using Pos.Shared;

namespace Pos.Application.Discounts;

// Publica las políticas al navegador para que arme la lista de descuentos.
public sealed class GetDiscountPoliciesInteractor(IDiscountPolicyCatalog catalog) : IGetDiscountPoliciesInputPort
{
    public IReadOnlyList<DiscountPolicyDto> Handle() =>
        catalog.All.Select(p => new DiscountPolicyDto(
            p.Code, p.Description, p.RequiresPercent, p.MaxPercent, p.MinimumAmount, p.RequiresIdentifiedCustomer)).ToList();
}
