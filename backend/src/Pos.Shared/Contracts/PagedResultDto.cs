namespace Pos.Shared;

// Una página de resultados: los elementos visibles y cuántos hay en total.
public sealed record PagedResultDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    // Siempre hay al menos una página, aunque esté vacía.
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}
