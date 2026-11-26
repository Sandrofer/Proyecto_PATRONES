namespace Pos.Domain.Customers;

// Objeto de valor: un número de cédula de identidad ecuatoriana válido.
// Reglas: 10 dígitos, provincia 01-24 (o 30 para ecuatorianos en el exterior), tercer
// dígito menor que 6 (persona natural) y dígito verificador por módulo 10.
public sealed record Cedula
{
    public string Value { get; }

    Cedula(string value) => Value = value;

    // Crea una cédula; lanza una excepción de dominio si no es válida.
    public static Cedula Create(string? value)
    {
        string text = (value ?? "").Trim();
        if (!IsValid(text))
            throw new DomainException($"La cédula '{text}' no es válida.");
        return new Cedula(text);
    }

    // Indica si el texto es una cédula válida (sin lanzar excepciones).
    public static bool IsValid(string? value)
    {
        // Debe tener exactamente 10 dígitos numéricos.
        if (value is null || value.Length != 10 || !value.All(char.IsAsciiDigit))
            return false;

        // Los dos primeros dígitos son la provincia.
        int province = (value[0] - '0') * 10 + (value[1] - '0');
        if (province is < 1 or > 24 && province != 30)
            return false;
        // El tercer dígito identifica a una persona natural (0 a 5).
        if (value[2] - '0' > 5)
            return false;

        // Algoritmo módulo 10: los dígitos en posición par se multiplican por 2
        // (si pasan de 9 se les resta 9) y los impares por 1; luego se suman.
        int total = 0;
        for (int i = 0; i < 9; i++)
        {
            int digit = (value[i] - '0') * (i % 2 == 0 ? 2 : 1);
            total += digit > 9 ? digit - 9 : digit;
        }

        // El dígito verificador es lo que falta para llegar a la siguiente decena.
        int check = (10 - total % 10) % 10;
        return check == value[9] - '0';
    }

    public override string ToString() => Value;
}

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
