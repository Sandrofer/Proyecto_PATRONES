using Pos.Shared;

namespace Pos.Application.Discounts;

// Puerto de entrada: caso de uso "listar las políticas de descuento".
public interface IGetDiscountPoliciesInputPort
{
    IReadOnlyList<DiscountPolicyDto> Handle();
}
