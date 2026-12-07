namespace Pos.Domain.Catalog;

// Utilidad de dinero: redondeo a 2 decimales (centavos), con el punto medio hacia arriba.
public static class Money
{
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
