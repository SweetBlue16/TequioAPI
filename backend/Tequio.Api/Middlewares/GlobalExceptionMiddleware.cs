using Microsoft.Data.SqlClient;
using System.Net;
using System.Text.Json;
using Tequio.Domain.Constants;
using Tequio.Domain.Email;
using Tequio.Domain.Services;

namespace Tequio.Api.Middlewares
{
    /// <summary>
    /// Centralized HTTP middleware that intercepts domain, validation, payment, email, and database
    /// exceptions and translates them into standardized JSON error responses (<c>{ "error": "..." }</c>).
    /// </summary>
    /// <remarks>
    /// Maps domain and infrastructure exceptions to HTTP status codes:
    /// <c>400</c> (<see cref="ArgumentException"/>),
    /// <c>401</c> (<see cref="UnauthorizedAccessException"/>),
    /// <c>402</c> (<see cref="OrderPaymentFailedException"/>),
    /// <c>403</c> (<see cref="ProductOwnershipException"/>, <see cref="ReportAccessForbiddenException"/>),
    /// <c>404</c> (<see cref="KeyNotFoundException"/>),
    /// <c>409</c> (<see cref="DeliveryPointConflictException"/>, <see cref="ProductConflictException"/>, <see cref="OrderConflictException"/>),
    /// <c>429</c> (<see cref="VerificationCodeRateLimitException"/> with <c>Retry-After</c> header),
    /// <c>500</c> (<see cref="SqlException"/>, <see cref="InvalidOperationException"/>),
    /// <c>502</c> (<see cref="PaymentProcessingException"/>), and
    /// <c>503</c> (<see cref="EmailDeliveryException"/>).
    /// </remarks>
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="GlobalExceptionMiddleware"/> class.
        /// </summary>
        /// <param name="next">Next middleware delegate in the ASP.NET Core request pipeline.</param>
        /// <param name="logger">Structured logger used to record intercepted warnings and errors.</param>
        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        /// <summary>
        /// Executes the downstream request pipeline and converts handled exceptions into JSON HTTP error responses.
        /// </summary>
        /// <param name="context">Current HTTP context for the incoming request.</param>
        /// <returns>Task representing the asynchronous middleware execution.</returns>
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (VerificationAttemptsExhaustedException ex)
            {
                await HandleExceptionAsync(context, HttpStatusCode.UnprocessableEntity, ex.Message);
            }
            catch (VerificationCodeRateLimitException ex)
            {
                context.Response.Headers.RetryAfter = ex.RetryAfterSeconds.ToString();
                await HandleExceptionAsync(context, HttpStatusCode.TooManyRequests, ex.Message);
            }
            catch (DeliveryPointConflictException ex)
            {
                _logger.LogWarning(ex, "Conflicto en punto de entrega.");
                await HandleExceptionAsync(context, HttpStatusCode.Conflict, ex.Message);
            }
            catch (ProductConflictException ex)
            {
                await HandleExceptionAsync(context, HttpStatusCode.Conflict, ex.Message);
            }
            catch (UnauthorizedAccessException ex) when (ex is ProductOwnershipException or DeliveryOwnershipException)
            {
                await HandleExceptionAsync(context, HttpStatusCode.Forbidden, ex.Message);
            }
            catch (OrderConflictException ex)
            {
                _logger.LogWarning(ex, "Conflicto en orden o entrega: {Message}", ex.Message);
                await HandleExceptionAsync(context, HttpStatusCode.Conflict, ex.Message);
            }
            catch (ReservationReleasedException ex)
            {
                await HandleExceptionAsync(context, HttpStatusCode.Gone, ex.Message);
            }
            catch (OrderPaymentFailedException ex)
            {
                _logger.LogWarning(ex, "Pago rechazado o fallido: {Message}", ex.Message);
                await HandleExceptionAsync(context, HttpStatusCode.PaymentRequired, ex.Message);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Validación incorrecta: {Message}", ex.Message);
                await HandleExceptionAsync(context, HttpStatusCode.BadRequest, ex.Message);
            }
            catch (ReportAccessForbiddenException ex)
            {
                _logger.LogWarning(ex, "Acceso prohibido al reporte: {Message}", ex.Message);
                await HandleExceptionAsync(context, HttpStatusCode.Forbidden, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "Acceso denegado: {Message}", ex.Message);
                await HandleExceptionAsync(context, HttpStatusCode.Unauthorized, ex.Message);
            }
            catch (EmailDeliveryException ex)
            {
                _logger.LogError(ex, "Fallo al enviar correo electrónico.");
                await HandleExceptionAsync(context, HttpStatusCode.ServiceUnavailable, ex.Message);
            }
            catch (PaymentProcessingException ex)
            {
                _logger.LogError(ex, "Fallo en el procesamiento de pago con Stripe.");
                await HandleExceptionAsync(context, HttpStatusCode.BadGateway, ex.Message);
            }
            catch (SqlException ex)
            {
                _logger.LogError(ex, "Error a nivel de base de datos.");
                await HandleExceptionAsync(context, HttpStatusCode.InternalServerError, ErrorMessages.DatabaseError);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogError(ex, "Operación inválida en el servidor.");
                await HandleExceptionAsync(context, HttpStatusCode.InternalServerError, ErrorMessages.DatabaseError);
            }
            catch (KeyNotFoundException ex)
            {
                _logger.LogWarning(ex, "Recurso no encontrado: {Message}", ex.Message);
                await HandleExceptionAsync(context, HttpStatusCode.NotFound, ex.Message);
            }
        }

        /// <summary>
        /// Writes a JSON payload containing the Spanish error message and sets the HTTP status code.
        /// </summary>
        /// <param name="context">Current HTTP context.</param>
        /// <param name="statusCode">HTTP status code to assign to the response.</param>
        /// <param name="message">Localized error message returned in the <c>error</c> JSON field.</param>
        /// <returns>Task representing the asynchronous response write operation.</returns>
        private static Task HandleExceptionAsync(HttpContext context, HttpStatusCode statusCode, string message)
        {
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)statusCode;
            return context.Response.WriteAsync(
                JsonSerializer.Serialize(new { error = message }),
                context.RequestAborted);
        }
    }
}