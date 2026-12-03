using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Orders
{
    /// <summary>
    /// Unit tests for <see cref="OrderService"/> covering checkout, compensation, history, and delivery validation.
    /// </summary>
    public class OrderServiceTest
    {
        private readonly Mock<IOrderRepository> _orderRepositoryMock;
        private readonly Mock<IStripePaymentService> _stripePaymentServiceMock;
        private readonly Mock<ILogger<OrderService>> _loggerMock;
        private readonly OrderService _service;

        /// <summary>
        /// Initializes test doubles and the system under test.
        /// </summary>
        public OrderServiceTest()
        {
            _orderRepositoryMock = new Mock<IOrderRepository>();
            _stripePaymentServiceMock = new Mock<IStripePaymentService>();
            _loggerMock = new Mock<ILogger<OrderService>>();

            _service = new OrderService(
                _orderRepositoryMock.Object,
                _stripePaymentServiceMock.Object,
                _loggerMock.Object);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithValidRequestShouldReturnCreatedOrderResponse()
        {
            int buyerId = 10;
            var request = new CreateOrderRequestDto
            {
                BatchId = 4,
                Packages = new List<OrderPackageItemDto>
                {
                    new() { PackageId = 1, Quantity = 2 }
                }
            };

            var atomicResult = new AtomicOrderResultDto
            {
                OrderId = 99,
                TotalPaid = 240.00m,
                DeliveryCode = "TQ-A1B2C3D4E5F6"
            };

            var stripeResult = new PaymentIntentResultDto
            {
                PaymentIntentId = "pi_sandbox_123",
                ClientSecret = "pi_sandbox_123_secret_abc",
                Status = "requires_payment_method",
                Amount = 240.00m,
                Currency = "mxn"
            };

            _orderRepositoryMock
                .Setup(r => r.CreateOrderAtomicAsync(buyerId, request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(atomicResult);

            _stripePaymentServiceMock
                .Setup(s => s.CreatePaymentIntentAsync(
                    atomicResult.TotalPaid,
                    "mxn",
                    It.IsAny<IDictionary<string, string>>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(stripeResult);

            CreateOrderResponseDto response = await _service.CreateOrderAsync(buyerId, request);

            Assert.Equal(99, response.OrderId);
            Assert.Equal("TQ-A1B2C3D4E5F6", response.DeliveryCode);
            Assert.Equal(240.00m, response.TotalPaid);
            Assert.Equal("pi_sandbox_123_secret_abc", response.ClientSecret);
            Assert.Equal("requires_payment_method", response.PaymentStatus);

            _orderRepositoryMock.Verify(
                r => r.RevertOrderStockAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithInsufficientStockShouldThrowOrderConflictWithoutCallingStripe()
        {
            int buyerId = 10;
            var request = new CreateOrderRequestDto
            {
                BatchId = 4,
                Packages = new List<OrderPackageItemDto>
                {
                    new() { PackageId = 1, Quantity = 50 }
                }
            };

            _orderRepositoryMock
                .Setup(r => r.CreateOrderAtomicAsync(buyerId, request, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OrderConflictException(ErrorMessages.InsufficientOrderStock));

            OrderConflictException exception = await Assert.ThrowsAsync<OrderConflictException>(
                () => _service.CreateOrderAsync(buyerId, request));

            Assert.Equal(ErrorMessages.InsufficientOrderStock, exception.Message);

            _stripePaymentServiceMock.Verify(
                s => s.CreatePaymentIntentAsync(
                    It.IsAny<decimal>(),
                    It.IsAny<string?>(),
                    It.IsAny<IDictionary<string, string>?>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithStripeFailureShouldRevertStockAndThrowPaymentFailedException()
        {
            int buyerId = 10;
            var request = new CreateOrderRequestDto
            {
                BatchId = 4,
                Packages = new List<OrderPackageItemDto>
                {
                    new() { PackageId = 1, Quantity = 1 }
                }
            };

            var atomicResult = new AtomicOrderResultDto
            {
                OrderId = 105,
                TotalPaid = 120.00m,
                DeliveryCode = "TQ-112233445566"
            };

            _orderRepositoryMock
                .Setup(r => r.CreateOrderAtomicAsync(buyerId, request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(atomicResult);

            _stripePaymentServiceMock
                .Setup(s => s.CreatePaymentIntentAsync(
                    atomicResult.TotalPaid,
                    "mxn",
                    It.IsAny<IDictionary<string, string>>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new PaymentProcessingException("Tarjeta declinada en Stripe Sandbox."));

            await Assert.ThrowsAsync<OrderPaymentFailedException>(
                () => _service.CreateOrderAsync(buyerId, request));

            _orderRepositoryMock.Verify(
                r => r.RevertOrderStockAsync(
                    105,
                    "Tarjeta declinada en Stripe Sandbox.",
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task TestGetBuyerOrdersAsyncWithValidBuyerShouldReturnOrderHistory()
        {
            int buyerId = 10;
            var expectedOrders = new List<BuyerOrderHistoryDto>
            {
                new()
                {
                    OrderId = 99,
                    BatchId = 4,
                    BatchName = "Cosecha de Café",
                    TotalPaid = 240.00m,
                    PaymentStatus = "Paid",
                    DeliveryCode = "TQ-A1B2C3D4E5F6",
                    DeliveryStatus = "Pending"
                }
            };

            _orderRepositoryMock
                .Setup(r => r.GetOrdersByBuyerAsync(buyerId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedOrders);

            List<BuyerOrderHistoryDto> result = await _service.GetBuyerOrdersAsync(buyerId);

            Assert.Single(result);
            Assert.Equal(99, result[0].OrderId);
            Assert.Equal("TQ-A1B2C3D4E5F6", result[0].DeliveryCode);
        }

        [Fact]
        public async Task TestValidatePhysicalDeliveryAsyncWithValidCodeShouldReturnConfirmation()
        {
            int producerId = 25;
            var request = new ValidateDeliveryRequestDto { DeliveryCode = "TQ-A1B2C3D4E5F6" };
            var expected = new ValidateDeliveryResponseDto
            {
                OrderId = 99,
                BatchId = 4,
                BuyerId = 10,
                DeliveryCode = "TQ-A1B2C3D4E5F6",
                DeliveryStatus = "Delivered",
                DeliveryValidationDate = DateTime.UtcNow,
                Message = "La entrega física se validó correctamente."
            };

            _orderRepositoryMock
                .Setup(r => r.ValidatePhysicalDeliveryAsync(
                    request.DeliveryCode,
                    producerId,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            ValidateDeliveryResponseDto result = await _service.ValidatePhysicalDeliveryAsync(producerId, request);

            Assert.Equal("Delivered", result.DeliveryStatus);
            Assert.Equal(99, result.OrderId);
        }

        [Fact]
        public async Task TestValidatePhysicalDeliveryAsyncWithBurnedCodeShouldPropagateConflictException()
        {
            int producerId = 25;
            var request = new ValidateDeliveryRequestDto { DeliveryCode = "TQ-USED123456" };

            _orderRepositoryMock
                .Setup(r => r.ValidatePhysicalDeliveryAsync(
                    request.DeliveryCode,
                    producerId,
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OrderConflictException(ErrorMessages.DeliveryCodeAlreadyUsed));

            OrderConflictException exception = await Assert.ThrowsAsync<OrderConflictException>(
                () => _service.ValidatePhysicalDeliveryAsync(producerId, request));

            Assert.Equal(ErrorMessages.DeliveryCodeAlreadyUsed, exception.Message);
        }

        [Fact]
        public async Task TestValidatePhysicalDeliveryAsyncWithNonOwnerProducerShouldPropagateUnauthorizedException()
        {
            int otherProducerId = 88;
            var request = new ValidateDeliveryRequestDto { DeliveryCode = "TQ-A1B2C3D4E5F6" };

            _orderRepositoryMock
                .Setup(r => r.ValidatePhysicalDeliveryAsync(
                    request.DeliveryCode,
                    otherProducerId,
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new UnauthorizedAccessException(ErrorMessages.DeliveryProducerUnauthorized));

            UnauthorizedAccessException exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => _service.ValidatePhysicalDeliveryAsync(otherProducerId, request));

            Assert.Equal(ErrorMessages.DeliveryProducerUnauthorized, exception.Message);
        }
    }
}