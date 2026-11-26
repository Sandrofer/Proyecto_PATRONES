namespace Pos.Frontend.Domain;

// Verificación de la cédula ecuatoriana (mismo algoritmo que la API) para dar respuesta inmediata.
// La API la valida otra vez: nunca se confía en el navegador.
public static class Cedula
{
    public static bool IsValid(string? value)
    {
        // Debe tener exactamente 10 dígitos numéricos.
        if (value is null || value.Length != 10 || !value.All(char.IsAsciiDigit))
            return false;

        // Los dos primeros dígitos son la provincia (01 a 24, o 30 para el exterior).
        int province = (value[0] - '0') * 10 + (value[1] - '0');
        if (province is < 1 or > 24 && province != 30)
            return false;
        // El tercer dígito debe ser 0 a 5 (persona natural).
        if (value[2] - '0' > 5)
            return false;

        // Algoritmo módulo 10 sobre los primeros 9 dígitos.
        int total = 0;
        for (int i = 0; i < 9; i++)
        {
            int digit = (value[i] - '0') * (i % 2 == 0 ? 2 : 1);
            total += digit > 9 ? digit - 9 : digit;
        }
        // El décimo dígito debe coincidir con el dígito verificador calculado.
        return (10 - total % 10) % 10 == value[9] - '0';
    }
}
