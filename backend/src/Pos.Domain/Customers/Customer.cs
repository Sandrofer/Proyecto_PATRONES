namespace Pos.Domain.Customers;

// Cliente de una venta. Una venta sin cliente es "consumidor final".
public sealed record Customer
{
    public const int MaxNameLength = 80;

    // Cédula del cliente.
    public Cedula Identification { get; }
    // Nombre del cliente, ya normalizado (sin espacios repetidos).
    public string Name { get; }

    Customer(Cedula identification, string name)
    {
        Identification = identification;
        Name = name;
    }

    // Crea un cliente validando la cédula y el nombre (3 a 80 caracteres, solo letras y . ' -).
    public static Customer Create(string? identification, string? name)
    {
        var cedula = Cedula.Create(identification);
        // Se quitan los espacios repetidos o sobrantes del nombre.
        string cleanName = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (cleanName.Length < 3)
            throw new DomainException("El nombre del cliente debe tener al menos 3 caracteres.");
        if (cleanName.Length > MaxNameLength)
            throw new DomainException($"El nombre del cliente no puede superar {MaxNameLength} caracteres.");
        if (!cleanName.All(c => char.IsLetter(c) || c is ' ' or '.' or '\'' or '-'))
            throw new DomainException("El nombre del cliente solo puede contener letras.");

        return new Customer(cedula, cleanName);
    }
}
