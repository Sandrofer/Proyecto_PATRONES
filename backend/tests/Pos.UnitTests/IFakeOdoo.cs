using Pos.Application.Ports;

namespace Pos.UnitTests;

// Un solo doble de Odoo para las pruebas de los casos de uso que necesitan varios puertos a la vez.
public interface IFakeOdoo : ICatalogGateway, IPosSessionGateway, ISaleRegistry;
