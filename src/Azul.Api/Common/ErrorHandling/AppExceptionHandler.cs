using System.Text.Json;
using Azul.Api.Common.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Azul.Api.Common.ErrorHandling;

public class AppExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var status = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            NotAvailableYetException => StatusCodes.Status404NotFound,
            ServiceUnavailableException => StatusCodes.Status503ServiceUnavailable,
            ConflictException => StatusCodes.Status409Conflict,
            ValidationFailedException => StatusCodes.Status400BadRequest,
            UnauthorizedException => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status500InternalServerError
        };

        var problem = new ProblemDetails { Status = status };

        if (exception is AppException appException)
        {
            problem.Detail = appException.Message;
            problem.Extensions["code"] = appException.Code;

            // Rechazo esperado (no es un error de la app): queda el código para entender qué pasó, sin datos personales.
            logger.LogWarning("Pedido rechazado: {Status} {Code} en {Method} {Path}",
                status, appException.Code, httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogError(exception, "Error inesperado en {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
            problem.Detail = "Ocurrió un error inesperado.";
            problem.Extensions["code"] = "server.unexpected";
        }

        if (exception is NotFoundException notFound)
        {
            problem.Extensions["resource"] = notFound.Resource;
            problem.Extensions["id"] = notFound.Id;
        }

        if (exception is ConflictException { Field: not null } conflict)
        {
            problem.Extensions["field"] = conflict.Field;
        }

        if (exception is ValidationFailedException validation)
        {
            problem.Extensions["errors"] = validation.Errors;
        }

        httpContext.Response.StatusCode = status;

        var written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem
        });

        // Si el cliente pide un formato que no es JSON (Swagger manda "Accept: text/plain"),
        // el writer por defecto no escribe nada; mandamos el JSON igual para no perder el detalle.
        if (!written)
        {
            await httpContext.Response.WriteAsJsonAsync(
                problem, (JsonSerializerOptions?)null, "application/problem+json", cancellationToken);
        }

        return true;
    }
}
