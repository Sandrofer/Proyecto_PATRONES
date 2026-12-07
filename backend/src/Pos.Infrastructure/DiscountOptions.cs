using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pos.Application.Ports;
using Pos.Domain.Discounts;
using Pos.Infrastructure.Idempotency;
using Pos.Infrastructure.Odoo;
using Pos.Infrastructure.Security;

namespace Pos.Infrastructure;

// Opciones de las políticas de descuento (sección "Discounts" de la configuración).
public sealed class DiscountOptions
{
    public const string Section = "Discounts";
    // Máximo del descuento manual, en %.
    public decimal ManualMaxPercent { get; set; } = 10m;
    // Compra mínima para el descuento por volumen.
    public decimal VolumeMinimumAmount { get; set; } = 100m;
    public decimal MinimumAmountForSeniorDiscount { get; set; } = 5m;
    // Porcentaje del descuento por volumen.
    public decimal VolumePercent { get; set; } = 5m;
    // Porcentaje del descuento de estudiante.
    public decimal StudentPercent { get; set; } = 10m;
    public decimal SeniorPercent { get; set; } = 8m;
}
