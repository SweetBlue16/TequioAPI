using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Tequio.Api.Middlewares;
using Tequio.Domain.Constants;
using Tequio.Domain.Email;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Http;

/// <summary>Verifies the public error contract at the middleware boundary.</summary>
public class FailureResponseTest
{
    public static TheoryData<Exception, int, string> Failures => new()
    {
        { new InvalidOperationException("private test diagnostic"), 500, ErrorMessages.DatabaseError },
        { new DeliveryPointConflictException("Duplicado"), 409, "Duplicado" },
        { new OrderConflictException("Sin inventario"), 409, "Sin inventario" },
        { new ProductOwnershipException("Sin permiso"), 403, "Sin permiso" },
        { new DeliveryOwnershipException("Entrega ajena"), 403, "Entrega ajena" },
        { new UnauthorizedAccessException("Sesión inválida"), 401, "Sesión inválida" },
        { new OrderPaymentFailedException("Pago rechazado"), 402, "Pago rechazado" },
        { new PaymentProcessingException("Pago pendiente"), 502, "Pago pendiente" },
        { new EmailDeliveryException("Correo no disponible", new IOException("private test diagnostic")),
            503, "Correo no disponible" },
        { new KeyNotFoundException("Punto inexistente"), 404, "Punto inexistente" },
        { new VerificationCodeRateLimitException("Espera para reenviar", 60), 429, "Espera para reenviar" }
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public Task TestInvokeWithDomainFailureShouldReturnOnlyPublicError(Exception error, int status, string message)
        => AssertResponseAsync(error, status, message);

    internal static async Task AssertResponseAsync(Exception error, int status, string message)
    {
        var context = new DefaultHttpContext();
        using var body = new MemoryStream();
        context.Response.Body = body;
        var middleware = new GlobalExceptionMiddleware(_ => throw error, NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);
        body.Position = 0;
        using var document = await JsonDocument.ParseAsync(body);
        var field = Assert.Single(document.RootElement.EnumerateObject());
        Assert.Equal("error", field.Name);
        Assert.Equal(message, field.Value.GetString());
        if (status == 429)
        {
            Assert.Equal("60", context.Response.Headers.RetryAfter.ToString());
        }
    }
}
