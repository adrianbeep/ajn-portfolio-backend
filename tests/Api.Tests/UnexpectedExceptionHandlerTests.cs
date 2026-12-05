using Api.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Api.Tests;

// El framework no loguea la excepcion cuando un IExceptionHandler la resuelve
// (ExceptionHandlerMiddlewareImpl suprime los diagnostics en ese caso). Si el
// handler no la loguea, un 500 que no venga del pipeline de MediatR se queda
// sin trace: en produccion no hay nada que mirar.
[TestFixture]
public class UnexpectedExceptionHandlerTests
{
    [Test]
    public async Task TryHandleAsync_LogsTheExceptionItHandles()
    {
        var logger = new CapturingLogger<UnexpectedExceptionHandler>();
        var handler = new UnexpectedExceptionHandler(logger);
        var context = new DefaultHttpContext();
        var exception = new InvalidOperationException("boom");

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        handled.Should().BeTrue();
        logger.Exceptions.Should().ContainSingle().Which.Should().BeSameAs(exception);
        logger.Levels.Should().ContainSingle().Which.Should().Be(LogLevel.Error);
    }

    [Test]
    public async Task TryHandleAsync_RespondsWithA500ProblemDetails()
    {
        var logger = new CapturingLogger<UnexpectedExceptionHandler>();
        var handler = new UnexpectedExceptionHandler(logger);
        var context = new DefaultHttpContext();
        var body = new MemoryStream();
        context.Response.Body = body;

        await handler.TryHandleAsync(context, new InvalidOperationException("boom"), CancellationToken.None);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        context.Response.ContentType.Should().Be("application/problem+json");

        body.Seek(0, SeekOrigin.Begin);
        var content = await new StreamReader(body).ReadToEndAsync();
        content.Should().Contain("An error occurred while processing your request.");
        content.Should().NotContain("boom");
    }

    // Un logger que se queda con lo que se le pasa. El paquete
    // Microsoft.Extensions.Logging.Testing haria lo mismo, pero por un paquete
    // mas no vale la pena para lo que se verifica aca.
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<Exception> Exceptions { get; } = new();
        public List<LogLevel> Levels { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Levels.Add(logLevel);

            if (exception is not null)
            {
                Exceptions.Add(exception);
            }
        }
    }
}
