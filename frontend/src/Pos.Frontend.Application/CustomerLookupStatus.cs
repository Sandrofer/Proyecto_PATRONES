namespace Pos.Frontend.Application;

// Resultado de buscar un cliente mientras el cajero escribe la cédula.
public enum CustomerLookupStatus
{
    // La cédula cambió mientras se consultaba: este resultado ya no sirve.
    Outdated,
    // La cédula está incompleta o no es válida: no se consulta.
    NotSearched,
    // El cliente existe en Odoo y se completó su nombre.
    Found,
    // Cliente nuevo.
    NotFound,
    // No se pudo consultar.
    Failed
}
