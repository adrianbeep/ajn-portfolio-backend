using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Api.Common;

// Red de seguridad del servidor: cualquier excepcion que el handler de
// dominio decline (un fallo de programacion, no un dato invalido) vuelve al
// cliente como un 500 con ProblemDetails.
//
// El cuerpo se escribe aqui y no con el ProblemDetailsService del
// framework porque ese escritor respeta el header Accept: con
// "Accept: text/html" no escribia nada y el cliente se quedaba con un 500
// pelado, sin cuerpo y sin tipo de contenido.
//
// El detalle no se escribe nunca: el mensaje de la excepcion, su tipo y su
// stack trace son informacion del servidor, no del cliente. Pero al log si:
// el framework no loguea la excepcion cuando un IExceptionHandler la resuelve
// (ExceptionHandlerMiddlewareImpl suprime los diagnostics en ese caso), asi
// que si este handler no la loguea, un 500 que venga de fuera del pipeline de
// MediatR se queda sin trace.
public sealed class UnexpectedExceptionHandler : IExceptionHandler
{
    private const string Title = "An error occurred while processing your request.";

    private readonly ILogger<UnexpectedExceptionHandler> _logger;

    public UnexpectedExceptionHandler(ILogger<UnexpectedExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            exception,
            "Excepcion no controlada: {Method} {Path}",
            httpContext.Request.Method,
            httpContext.Request.Path);

        await ProblemDetailsResponse.WriteAsync(
            httpContext,
            StatusCodes.Status500InternalServerError,
            Title,
            detail: null,
            cancellationToken);

        return true;
    }
}
