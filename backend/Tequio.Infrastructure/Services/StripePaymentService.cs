using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Stripe;
using Tequio.Domain.Constants;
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
                throw new ArgumentException(ErrorMessages.PaymentAmountMustBePositive, nameof(amount));
            }

            long amountInCents = ConvertToMinorUnits(amount);

            if (amountInCents <= 0)
            {
                throw new ArgumentException(ErrorMessages.PaymentAmountTooSmall, nameof(amount));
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
                throw new ArgumentException(ErrorMessages.PaymentIntentIdRequired, nameof(paymentIntentId));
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
                    HasCardDecline = paymentIntent.Status == "requires_payment_method"
                        && paymentIntent.LastPaymentError?.Type == "card_error",
                    OrderId = paymentIntent.Metadata?.GetValueOrDefault("orderId"),
                    BuyerId = paymentIntent.Metadata?.GetValueOrDefault("buyerId"),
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

        /// <inheritdoc />
        public async Task<bool> CancelDeclinedIntentAsync(string intentId, CancellationToken cancellationToken)
        {
            try
            {
                var intent = await _paymentIntentService.CancelAsync(intentId,
                    requestOptions: new RequestOptions { IdempotencyKey = $"release-{intentId}" },
                    cancellationToken: cancellationToken);
                return intent.Id == intentId && intent.Status == "canceled";
            }
            catch (StripeException exception)
            {
                throw new PaymentProcessingException("No se pudo verificar la cancelación del pago.", exception);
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
                "requires_payment_method" => ErrorMessages.PaymentRequiresMethod,
                "requires_action" => ErrorMessages.PaymentRequiresAction,
                "processing" => ErrorMessages.PaymentStillProcessing,
                "canceled" => ErrorMessages.PaymentIntentCanceled,
                _ => ErrorMessages.PaymentNotConfirmed
            };
        }

        private static string MapStripeErrorToUserMessage(StripeException exception)
        {
            string? errorCode = exception.StripeError?.Code;

            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                return MapStripeCodeToUserMessage(errorCode);
            }

            return ErrorMessages.PaymentProcessingUnavailable;
        }

        private static string MapStripeCodeToUserMessage(string errorCode)
        {
            return errorCode switch
            {
                "card_declined" => ErrorMessages.PaymentCardDeclined,
                "insufficient_funds" => ErrorMessages.PaymentInsufficientFunds,
                "expired_card" => ErrorMessages.PaymentExpiredCard,
                "incorrect_cvc" => ErrorMessages.PaymentIncorrectCvc,
                "resource_missing" => ErrorMessages.PaymentRecordNotFound,
                _ => ErrorMessages.PaymentProcessingUnavailable
            };
        }
    }
}
