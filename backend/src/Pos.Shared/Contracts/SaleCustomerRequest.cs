namespace Pos.Shared;

// Cliente identificado con una cédula ecuatoriana.
public sealed record SaleCustomerRequest(string Identification, string Name);
