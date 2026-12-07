using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Stripe;
using System.Net;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Tequio.Infrastructure.Configuration;
using Tequio.Infrastructure.Services;
using Xunit;

namespace Tequio.Tests.Payments
{
    /// <summary>
    /// Unit tests for <see cref="StripePaymentService"/>.
    /// </summary>
    public class StripePaymentServiceTest
    {
        private readonly Mock<PaymentIntentService> _paymentIntentServiceMock;
        private readonly Mock<ILogger<StripePaymentService>> _loggerMock;
        private readonly IOptions<StripeSettings> _stripeOptions;
        private readonly StripePaymentService _service;

        /// <summary>
        /// Initializes mocks and the service under test.
        /// </summary>
        public StripePaymentServiceTest()
        {
            _paymentIntentServiceMock = new Mock<PaymentIntentService>();
            _loggerMock = new Mock<ILogger<StripePaymentService>>();
            _loggerMock.Setup(log => log.IsEnabled(LogLevel.Information)).Returns(true);
            _stripeOptions = Options.Create(new StripeSettings
            {
                SecretKey = "sk_test_mock_key",
                Currency = "mxn"
            });

            _service = new StripePaymentService(
                _paymentIntentServiceMock.Object,
                _stripeOptions,
                _loggerMock.Object);
        }

        /// <summary>
        /// Verifies that unsettled intents never count as successful payments.
        /// </summary>
        [Theory]
        [InlineData("requires_action", "verificación")]
        [InlineData("requires_payment_method", "otro método")]
        [InlineData("processing", "proceso")]
        [InlineData("canceled", "cancelado")]
        [InlineData("unknown", "confirmado")]
        public async Task TestConfirmWithUnsettledIntentShouldExplainStatusWithoutReportingSuccess(string status, string expected)
        {
            _paymentIntentServiceMock.Setup(service => service.GetAsync("pi_pending",
                It.IsAny<PaymentIntentGetOptions?>(), It.IsAny<RequestOptions?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PaymentIntent { Id = "pi_pending", Status = status });

            var result = await _service.ConfirmPaymentStatusAsync(" pi_pending ");

            Assert.False(result.IsSucceeded);
            Assert.Contains(expected, result.FailureMessage);
        }

        [Fact]
        public async Task TestCreatePaymentIntentWithValidAmountShouldConvertToCentsAndReturnClientSecret()
        {
            PaymentIntentCreateOptions? capturedOptions = null;
            Dictionary<string, string> metadata = new Dictionary<string, string>
            {
                ["orderId"] = "42",
                ["batchId"] = "7"
            };

            _paymentIntentServiceMock
                .Setup(service => service.CreateAsync(
                    It.IsAny<PaymentIntentCreateOptions>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()))
                .Callback<PaymentIntentCreateOptions, RequestOptions?, CancellationToken>(
                    (options, _, _) => capturedOptions = options)
                .ReturnsAsync(new PaymentIntent
                {
                    Id = "pi_test_123456",
                    ClientSecret = "pi_test_123456_secret_abc",
                    Status = "requires_payment_method",
                    Amount = 14995,
                    Currency = "mxn"
                });

            PaymentIntentResultDto result = await _service.CreatePaymentIntentAsync(
                amount: 149.95m,
                currency: null,
                metadata: metadata);

            Assert.NotNull(capturedOptions);
            Assert.Equal(14995L, capturedOptions!.Amount);
            Assert.Equal("mxn", capturedOptions.Currency);
            Assert.Equal("42", capturedOptions.Metadata["orderId"]);
            Assert.Equal("7", capturedOptions.Metadata["batchId"]);
            Assert.Equal("pi_test_123456", result.PaymentIntentId);
            Assert.Equal("pi_test_123456_secret_abc", result.ClientSecret);
            Assert.Equal("requires_payment_method", result.Status);
            Assert.Equal(149.95m, result.Amount);
            Assert.Equal("mxn", result.Currency);
        }

        /// <summary>
        /// Verifies that zero, negative, or sub-cent amounts are rejected before calling Stripe.
        /// </summary>
        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(-250.75)]
        [InlineData(0.001)]
        public async Task TestCreatePaymentIntentWithInvalidAmountShouldThrowArgumentException(decimal invalidAmount)
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.CreatePaymentIntentAsync(invalidAmount));

            _paymentIntentServiceMock.Verify(
                service => service.CreateAsync(
                    It.IsAny<PaymentIntentCreateOptions>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        /// <summary>
        /// Verifies that a StripeException during creation is translated to PaymentProcessingException.
        /// </summary>
        [Fact]
        public async Task TestCreatePaymentIntentWithStripeExceptionShouldThrowPaymentProcessingException()
        {
            StripeException stripeException = new StripeException(
                HttpStatusCode.PaymentRequired,
                new StripeError
                {
                    Code = "card_declined",
                    Type = "card_error",
                    Message = "Your card was declined."
                },
                "Your card was declined.");

            _paymentIntentServiceMock
                .Setup(service => service.CreateAsync(
                    It.IsAny<PaymentIntentCreateOptions>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(stripeException);

            PaymentProcessingException exception = await Assert.ThrowsAsync<PaymentProcessingException>(
                () => _service.CreatePaymentIntentAsync(100.00m));

            Assert.Equal(ErrorMessages.PaymentCardDeclined, exception.Message);
            Assert.Same(stripeException, exception.InnerException);
        }

        /// <summary>
        /// Verifies that a succeeded payment intent returns IsSucceeded as true with no failure message.
        /// </summary>
        [Fact]
        public async Task TestConfirmPaymentStatusWithSucceededIntentShouldReturnSucceededResult()
        {
            _paymentIntentServiceMock
                .Setup(service => service.GetAsync(
                    "pi_test_success",
                    It.IsAny<PaymentIntentGetOptions?>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PaymentIntent
                {
                    Id = "pi_test_success",
                    Metadata = new Dictionary<string, string> { ["orderId"] = "42", ["buyerId"] = "9" },
                    Status = "succeeded"
                });

            PaymentConfirmationResultDto result = await _service.ConfirmPaymentStatusAsync("pi_test_success");

            Assert.Equal("pi_test_success", result.PaymentIntentId);
            Assert.Equal("42", result.OrderId);
            Assert.Equal("9", result.BuyerId);
            Assert.Equal("succeeded", result.Status);
            Assert.True(result.IsSucceeded);
            Assert.Null(result.FailureMessage);
        }

        /// <summary>
        /// Verifies that a failed payment intent returns IsSucceeded as false and a clear Spanish message.
        /// </summary>
        [Fact]
        public async Task TestConfirmPaymentStatusWithFailedIntentShouldReturnFailedResultWithSpanishMessage()
        {
            _paymentIntentServiceMock
                .Setup(service => service.GetAsync(
                    "pi_test_failed",
                    It.IsAny<PaymentIntentGetOptions?>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new PaymentIntent
                {
                    Id = "pi_test_failed",
                    Status = "requires_payment_method",
                    LastPaymentError = new StripeError
                    {
                        Code = "insufficient_funds"
                    }
                });

            PaymentConfirmationResultDto result = await _service.ConfirmPaymentStatusAsync("pi_test_failed");

            Assert.Equal("pi_test_failed", result.PaymentIntentId);
            Assert.Equal("requires_payment_method", result.Status);
            Assert.False(result.IsSucceeded);
            Assert.False(string.IsNullOrWhiteSpace(result.FailureMessage));
            Assert.Equal(ErrorMessages.PaymentInsufficientFunds, result.FailureMessage);
        }

        /// <summary>
        /// Verifies that an empty payment intent identifier throws ArgumentException.
        /// </summary>
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task TestConfirmPaymentStatusWithEmptyIdShouldThrowArgumentException(string invalidId)
        {
            await Assert.ThrowsAsync<ArgumentException>(
                () => _service.ConfirmPaymentStatusAsync(invalidId));

            _paymentIntentServiceMock.Verify(
                service => service.GetAsync(
                    It.IsAny<string>(),
                    It.IsAny<PaymentIntentGetOptions?>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        /// <summary>
        /// Verifies that a StripeException during confirmation is translated to PaymentProcessingException.
        /// </summary>
        [Fact]
        public async Task TestConfirmPaymentStatusWithStripeExceptionShouldThrowPaymentProcessingException()
        {
            StripeException stripeException = new StripeException(
                HttpStatusCode.NotFound,
                new StripeError
                {
                    Code = "resource_missing",
                    Type = "invalid_request_error",
                    Message = "No such payment_intent."
                },
                "No such payment_intent.");

            _paymentIntentServiceMock
                .Setup(service => service.GetAsync(
                    "pi_test_missing",
                    It.IsAny<PaymentIntentGetOptions?>(),
                    It.IsAny<RequestOptions?>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(stripeException);

            PaymentProcessingException exception = await Assert.ThrowsAsync<PaymentProcessingException>(
                () => _service.ConfirmPaymentStatusAsync("pi_test_missing"));

            Assert.Equal(ErrorMessages.PaymentRecordNotFound, exception.Message);
            Assert.Same(stripeException, exception.InnerException);
        }
    }
}
