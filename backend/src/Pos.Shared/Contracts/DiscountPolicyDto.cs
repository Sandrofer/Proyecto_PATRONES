namespace Pos.Shared;

// MinimumAmount / RequiresIdentifiedCustomer permiten que el navegador avise antes de llamar a la API.
public sealed record DiscountPolicyDto(string Code, string Description, bool RequiresPercent, decimal? MaxPercent,
    decimal? MinimumAmount = null, bool RequiresIdentifiedCustomer = false);
