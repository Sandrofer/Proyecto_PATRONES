using Pos.Shared;

namespace Pos.Frontend.Application;

// Resultado de intentar cobrar: si salió bien, si quedó incierto, el mensaje y el registro de Odoo.
public sealed record CheckoutResult(bool Success, bool Uncertain, string Message, SaleRegistrationDto? Registration);
