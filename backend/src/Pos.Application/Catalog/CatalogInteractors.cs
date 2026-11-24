using Pos.Application.Ports;
using Pos.Domain.Catalog;
using Pos.Shared;

namespace Pos.Application.Catalog;

public interface ISearchProductsInputPort
{
    Task<IReadOnlyList<ProductDto>> HandleAsync(string? name, string? code, CancellationToken ct);
}

public sealed class SearchProductsInteractor(IPosGateway gateway) : ISearchProductsInputPort
{
    const int MaxResults = 40;

    public async Task<IReadOnlyList<ProductDto>> HandleAsync(string? name, string? code, CancellationToken ct)
    {
        string? nameTerm = name?.Trim();
        string? codeTerm = code?.Trim();
        if (InputRules.ValidateSearch(nameTerm) is string nameError)
            throw ValidationException.For("name", nameError);
        if (InputRules.ValidateProductCode(codeTerm) is string codeError)
            throw ValidationException.For("code", codeError);

        var products = await gateway.SearchProductsAsync(
            string.IsNullOrEmpty(nameTerm) ? null : nameTerm,
            string.IsNullOrEmpty(codeTerm) ? null : codeTerm, MaxResults, ct);
        return products.Where(p => p.AvailableInPos).Select(ToDto).ToList();
    }

    static ProductDto ToDto(CatalogProduct p) =>
        new(p.Id, p.Name, p.Code, p.UnitPrice, p.Taxes.TotalPercent, p.Taxes.PriceIncluded, p.QuantityAvailable,
            p.ImageBase64 is null ? null : $"data:image/png;base64,{p.ImageBase64}");
}

public interface IGetActiveSessionInputPort
{
    Task<PosSessionDto> HandleAsync(CancellationToken ct);
}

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
