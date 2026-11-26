using Pos.Application.Ports;
using Pos.Domain.Catalog;
using Pos.Shared;

namespace Pos.Application.Catalog;

// Puerto de entrada: caso de uso "buscar productos".
public interface ISearchProductsInputPort
{
    Task<IReadOnlyList<ProductDto>> HandleAsync(string? name, string? code, CancellationToken ct);
}

// Busca productos en Odoo por nombre y/o código, validando antes los textos.
public sealed class SearchProductsInteractor(IPosGateway gateway) : ISearchProductsInputPort
{
    // Máximo de productos que se devuelven por búsqueda.
    const int MaxResults = 40;

    public async Task<IReadOnlyList<ProductDto>> HandleAsync(string? name, string? code, CancellationToken ct)
    {
        string? nameTerm = name?.Trim();
        string? codeTerm = code?.Trim();
        // Se validan los caracteres y la longitud de cada filtro.
        if (InputRules.ValidateSearch(nameTerm) is string nameError)
            throw ValidationException.For("name", nameError);
        if (InputRules.ValidateProductCode(codeTerm) is string codeError)
            throw ValidationException.For("code", codeError);

        // Un filtro vacío se trata como "sin filtro" (null).
        var products = await gateway.SearchProductsAsync(
            string.IsNullOrEmpty(nameTerm) ? null : nameTerm,
            string.IsNullOrEmpty(codeTerm) ? null : codeTerm, MaxResults, ct);
        return products.Where(p => p.AvailableInPos).Select(ToDto).ToList();
    }

    // Convierte el producto del dominio en el DTO que ve el navegador (imagen como data URL).
    static ProductDto ToDto(CatalogProduct p) =>
        new(p.Id, p.Name, p.Code, p.UnitPrice, p.Taxes.TotalPercent, p.Taxes.PriceIncluded, p.QuantityAvailable,
            p.ImageBase64 is null ? null : $"data:image/png;base64,{p.ImageBase64}");
}

// Puerto de entrada: caso de uso "consultar la sesión de caja activa".
public interface IGetActiveSessionInputPort
{
    Task<PosSessionDto> HandleAsync(CancellationToken ct);
}

// Devuelve la sesión de caja abierta con sus métodos de pago, o 404 si no hay.
public sealed class GetActiveSessionInteractor(IPosGateway gateway) : IGetActiveSessionInputPort
{
    public async Task<PosSessionDto> HandleAsync(CancellationToken ct)
    {
        var session = await gateway.GetActiveSessionAsync(ct);
        if (session is null || !session.IsOpen)
            throw new NotFoundException("No hay una sesión POS abierta en Odoo.");

        return new PosSessionDto(session.Id, session.Name, session.State, session.ConfigId, session.ConfigName,
            session.PaymentMethods.Select(m => new PaymentMethodDto(m.Id, m.Name, m.IsCash)).ToList());
    }
}
