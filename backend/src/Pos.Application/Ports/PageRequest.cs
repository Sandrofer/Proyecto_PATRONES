namespace Pos.Application.Ports;

// Página solicitada: número (desde 1) y tamaño.
public sealed record PageRequest(int Number, int Size)
{
    // Tope que evita desbordar el cálculo del desplazamiento.
    const int MaxNumber = 100_000;

    // Crea la página corrigiendo números ausentes o fuera de rango.
    public static PageRequest Of(int? number, int size) => new(Math.Clamp(number ?? 1, 1, MaxNumber), size);

    // Cantidad de resultados que se saltan.
    public int Offset => (Number - 1) * Size;
}
