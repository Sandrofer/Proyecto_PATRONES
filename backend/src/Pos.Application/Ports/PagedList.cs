namespace Pos.Application.Ports;

// Los elementos de una página junto con el total de resultados que cumplen la búsqueda.
public sealed record PagedList<T>(IReadOnlyList<T> Items, int TotalCount);
