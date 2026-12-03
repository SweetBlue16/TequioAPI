using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Tequio.Infrastructure.Configuration;

namespace Tequio.Infrastructure.Services
{
    /// <summary>
    /// Stripe Sandbox implementation of <see cref="IStripePaymentService"/>.
    /// </summary>
    public class StripePaymentService : IStripePaymentService
    {
        private const string DefaultCurrency = "mxn";
        private const string SucceededStatus = "succeeded";

        private readonly PaymentIntentService _paymentIntentService;
        private readonly StripeSettings _stripeSettings;
        private readonly ILogger<StripePaymentService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="StripePaymentService"/> class.
        /// </summary>
        /// <param name="paymentIntentService">Stripe service used to manage payment intents.</param>
        /// <param name="stripeSettings">Typed Stripe configuration options.</param>
        /// <param name="logger">Logger instance for diagnostic events.</param>
        public StripePaymentService(
            PaymentIntentService paymentIntentService,
            IOptions<StripeSettings> stripeSettings,
            ILogger<StripePaymentService> logger)
        {
            _paymentIntentService = paymentIntentService;
            _stripeSettings = stripeSettings.Value;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<PaymentIntentResultDto> CreatePaymentIntentAsync(
            decimal amount,
            string? currency = null,
            IDictionary<string, string>? metadata = null,
            CancellationToken cancellationToken = default)
        {
            if (amount <= 0m)
            {
                throw new ArgumentException("El monto del pago debe ser mayor a cero.", nameof(amount));
            }

            long amountInCents = ConvertToMinorUnits(amount);

            if (amountInCents <= 0)
            {
                throw new ArgumentException("El monto del pago es demasiado pequeño para procesarse.", nameof(amount));
            }

            string normalizedCurrency = ResolveCurrency(currency);

            PaymentIntentCreateOptions createOptions = new PaymentIntentCreateOptions
            {
                Amount = amountInCents,
                Currency = normalizedCurrency,
                AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
                {
                    Enabled = true
                },
                Metadata = metadata is not null
                    ? new Dictionary<string, string>(metadata)
                    : new Dictionary<string, string>()
            };

            try
            {
                if (_logger.IsEnabled(LogLevel.Information))
                {
                    _logger.LogInformation(
                        "Creando intento de pago en Stripe Sandbox por {AmountInCents} centavos ({Currency}).",
                        amountInCents,
                        normalizedCurrency);
                }

                PaymentIntent paymentIntent = await _paymentIntentService.CreateAsync(
                    createOptions,
                    requestOptions: null,
                    cancellationToken: cancellationToken);

                if (_logger.IsEnabled(LogLevel.Information))
                {
                    _logger.LogInformation(
                        "Intento de pago creado en Stripe con identificador {PaymentIntentId} y estado {Status}.",
                        paymentIntent.Id,
                        paymentIntent.Status);
                }

                return new PaymentIntentResultDto
                {
                    PaymentIntentId = paymentIntent.Id,
                    ClientSecret = paymentIntent.ClientSecret ?? string.Empty,
                    Status = paymentIntent.Status,
                    Amount = amount,
                    Currency = paymentIntent.Currency ?? normalizedCurrency
                };
            }
            catch (StripeException ex)
            {
                _logger.LogError(
                    ex,
                    "Error de Stripe al crear el intento de pago. Código: {StripeCode}, Tipo: {StripeType}.",
                    ex.StripeError?.Code,
                    ex.StripeError?.Type);

                throw new PaymentProcessingException(MapStripeErrorToUserMessage(ex), ex);
            }
        }

        /// <inheritdoc />
        public async Task<PaymentConfirmationResultDto> ConfirmPaymentStatusAsync(
            string paymentIntentId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(paymentIntentId))
            {
                throw new ArgumentException(
                    "El identificador del intento de pago es obligatorio.",
                    nameof(paymentIntentId));
            }

            string normalizedId = paymentIntentId.Trim();

            try
            {
                if (_logger.IsEnabled(LogLevel.Information))
                {
                    _logger.LogInformation(
                        "Consultando el estado del intento de pago {PaymentIntentId} en Stripe Sandbox.",
                        normalizedId);
                }

                PaymentIntent paymentIntent = await _paymentIntentService.GetAsync(
                    normalizedId,
                    options: null,
                    requestOptions: null,
                    cancellationToken: cancellationToken);

                bool isSucceeded = string.Equals(
                    paymentIntent.Status,
                    SucceededStatus,
                    StringComparison.OrdinalIgnoreCase);

                string? failureMessage = isSucceeded
                    ? null
                    : ResolveFailureMessage(paymentIntent);

                return new PaymentConfirmationResultDto
                {
                    PaymentIntentId = paymentIntent.Id,
                    Status = paymentIntent.Status,
                    IsSucceeded = isSucceeded,
                    FailureMessage = failureMessage
                };
            }
            catch (StripeException ex)
            {
                _logger.LogError(
                    ex,
                    "Error de Stripe al verificar el intento de pago {PaymentIntentId}. Código: {StripeCode}.",
                    normalizedId,
                    ex.StripeError?.Code);

                throw new PaymentProcessingException(MapStripeErrorToUserMessage(ex), ex);
            }
        }

        private static long ConvertToMinorUnits(decimal amount)
        {
            decimal roundedMinorUnits = Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);
            return Convert.ToInt64(roundedMinorUnits);
        }

        private string ResolveCurrency(string? currency)
        {
            if (!string.IsNullOrWhiteSpace(currency))
            {
                return currency.Trim().ToLowerInvariant();
            }

            if (!string.IsNullOrWhiteSpace(_stripeSettings.Currency))
            {
                return _stripeSettings.Currency.Trim().ToLowerInvariant();
            }

            return DefaultCurrency;
        }

        private static string ResolveFailureMessage(PaymentIntent paymentIntent)
        {
            string? errorCode = paymentIntent.LastPaymentError?.Code;

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return MapStripeCodeToUserMessage(errorCode);
            }

            return paymentIntent.Status switch
            {
                "requires_payment_method" => "El pago no pudo completarse. Intenta nuevamente con otro método de pago.",
                "requires_action" => "El pago requiere una verificación adicional de tu banco para completarse.",
                "processing" => "El pago sigue en proceso. Espera unos momentos y verifica nuevamente.",
                "canceled" => "El intento de pago fue cancelado antes de completarse.",
                _ => "El pago aún no ha sido confirmado. Intenta nuevamente."
            };
        }

        private static string MapStripeErrorToUserMessage(StripeException exception)
        {
            string? errorCode = exception.StripeError?.Code;

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return MapStripeCodeToUserMessage(errorCode);
            }

            return "No fue posible procesar el pago en este momento. Intenta nuevamente más tarde.";
        }

        private static string MapStripeCodeToUserMessage(string errorCode)
        {
            return errorCode switch
            {
                "card_declined" => "Tu tarjeta fue rechazada. Verifica los datos o intenta con otro método de pago.",
                "insufficient_funds" => "La tarjeta no cuenta con fondos suficientes para completar el pago.",
                "expired_card" => "La tarjeta ingresada está vencida. Intenta con otra tarjeta.",
                "incorrect_cvc" => "El código de seguridad de la tarjeta es incorrecto.",
                "resource_missing" => "No se encontró el registro de pago solicitado.",
                _ => "No fue posible procesar el pago en este momento. Intenta nuevamente más tarde."
            };
        }
    }
}