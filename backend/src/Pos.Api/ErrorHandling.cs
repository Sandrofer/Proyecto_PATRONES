using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Pos.Application;

namespace Pos.Api;

// Traduce las excepciones de Application en respuestas ProblemDetails consistentes
// (RNF-08). Los endpoints nunca arman respuestas de error a mano.
public sealed class ProblemDetailsExceptionHandler(IProblemDetailsService problemDetails, ILogger<ProblemDetailsExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // Cada tipo de excepción corresponde a un código HTTP y un título.
        var (status, title) = exception switch
        {
            ValidationException => (StatusCodes.Status400BadRequest, "Datos no válidos"),
            AuthenticationFailedException => (StatusCodes.Status401Unauthorized, "Acceso denegado"),
            OperatorNotAuthorizedException => (StatusCodes.Status403Forbidden, "Sin permiso de Punto de venta"),
            OperatorBlockedException => (StatusCodes.Status403Forbidden, "Usuario bloqueado"),
            NotFoundException => (StatusCodes.Status404NotFound, "No encontrado"),
            OperationInProgressException => (StatusCodes.Status409Conflict, "Operación en curso"),
            ExternalServiceRejectedException => (StatusCodes.Status502BadGateway, "Odoo rechazó la operación"),
            ExternalServiceUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Odoo no disponible"),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Solicitud mal formada"),
            _ => (StatusCodes.Status500InternalServerError, "Error inesperado")
        };

        // Solo los errores inesperados se registran en el log.
        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled error");

        // En los errores inesperados no se exponen detalles internos al cliente.
        var details = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = exception switch
            {
                _ when status == StatusCodes.Status500InternalServerError => "Ocurrió un error inesperado en el servidor.",
                // El mensaje del framework viene en inglés: se reemplaza por uno comprensible.
                BadHttpRequestException => "La solicitud no tiene el formato esperado.",
                _ => exception.Message
            }
        };
        // Los errores de validación incluyen el detalle por campo.
        if (exception is ValidationException validation)
            details.Extensions["errors"] = validation.Errors;

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = details,
            Exception = exception
        });
    }
}
