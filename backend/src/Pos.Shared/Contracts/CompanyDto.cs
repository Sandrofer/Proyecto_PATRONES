namespace Pos.Shared;

// Datos del emisor que se imprimen en el comprobante de venta (leídos de la compañía de Odoo).
public sealed record CompanyDto(string Name, string? Vat, string? Street, string? City, string? Phone, string? Email);
