using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Domain.Repositories;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Orders
{
    /// <summary>
    /// Unit tests for <see cref="OrderService"/> covering checkout, SMTP receipt dispatch,
    /// compensation, history, and delivery validation.
    /// </summary>
    public class OrderServiceTest
    {
        private readonly Mock<IOrderRepository> _orderRepositoryMock;
        private readonly Mock<IDeliveryReadRepository> _deliveryReadRepositoryMock;
        private readonly Mock<IStripePaymentService> _stripePaymentServiceMock;
        private readonly Mock<IEmailService> _emailServiceMock;
        private readonly Mock<IUserRepository> _userRepositoryMock;
        private readonly Mock<IBatchRepository> _batchRepositoryMock;
        private readonly Mock<ILogger<OrderService>> _loggerMock;
        private readonly OrderService _service;

        /// <summary>
        /// Initializes test doubles and the system under test.
        /// </summary>
        public OrderServiceTest()
        {
            _orderRepositoryMock = new Mock<IOrderRepository>();
            _deliveryReadRepositoryMock = new Mock<IDeliveryReadRepository>();
            _stripePaymentServiceMock = new Mock<IStripePaymentService>();
            _emailServiceMock = new Mock<IEmailService>();
            _userRepositoryMock = new Mock<IUserRepository>();
            _batchRepositoryMock = new Mock<IBatchRepository>();
            _loggerMock = new Mock<ILogger<OrderService>>();

            _service = new OrderService(
                _orderRepositoryMock.Object,
                _deliveryReadRepositoryMock.Object,
                _stripePaymentServiceMock.Object,
                _emailServiceMock.Object,
                _userRepositoryMock.Object,
                _batchRepositoryMock.Object,
                _loggerMock.Object);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithValidRequestShouldReturnCreatedOrderResponse()
        {
            int buyerId = 10;
            CreateOrderRequestDto request = CreateSampleOrderRequest();
            AtomicOrderResultDto atomicResult = CreateSampleAtomicResult();
            PaymentIntentResultDto stripeResult = CreateSamplePaymentIntentResult();

            SetupSuccessfulOrderAndReceiptDependencies(buyerId, request, atomicResult, stripeResult);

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
        public async Task TestCreateOrderAsyncWithConfirmedOrderShouldSendOrderReceiptEmailOnceWithExpectedData()
        {
            int buyerId = 10;
            CreateOrderRequestDto request = CreateSampleOrderRequest();
            AtomicOrderResultDto atomicResult = CreateSampleAtomicResult();
            PaymentIntentResultDto stripeResult = CreateSamplePaymentIntentResult();
            OrderReceiptEmailDto? capturedReceipt = null;

            SetupSuccessfulOrderAndReceiptDependencies(buyerId, request, atomicResult, stripeResult);

            _emailServiceMock
                .Setup(e => e.SendOrderReceiptEmailAsync(
                    It.IsAny<OrderReceiptEmailDto>(),
                    It.IsAny<CancellationToken>()))
                .Callback<OrderReceiptEmailDto, CancellationToken>((receipt, _) => capturedReceipt = receipt)
                .Returns(Task.CompletedTask);

            CreateOrderResponseDto response = await _service.CreateOrderAsync(buyerId, request);

            Assert.Equal(99, response.OrderId);

            _emailServiceMock.Verify(
                e => e.SendOrderReceiptEmailAsync(
                    It.IsAny<OrderReceiptEmailDto>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);

            Assert.NotNull(capturedReceipt);
            Assert.Equal("comprador@tequio.mx", capturedReceipt.BuyerEmail);
            Assert.Equal("María López Pérez", capturedReceipt.BuyerName);
            Assert.Equal("TQ-000099", capturedReceipt.OrderFolio);
            Assert.Equal(240.00m, capturedReceipt.TotalAmount);
            Assert.Equal("TQ-A1B2C3D4E5F6", capturedReceipt.DeliveryCode);
            Assert.Equal("Mercado Jáuregui", capturedReceipt.DeliveryPointName);
            Assert.Equal("Revolución 120, Centro, Xalapa, 91000", capturedReceipt.DeliveryPointAddress);
            Assert.Equal("Sábados de 09:00 a 14:00", capturedReceipt.DeliveryPointBusinessHours);
            Assert.Single(capturedReceipt.Packages);
            Assert.Equal("Bolsa de Café 1kg", capturedReceipt.Packages[0].PackageName);
            Assert.Equal(2, capturedReceipt.Packages[0].Quantity);
            Assert.Equal(240.00m, capturedReceipt.Packages[0].Subtotal);
            Assert.Equal("Don José Hernández", capturedReceipt.ProducerName);
            Assert.NotEqual(default, capturedReceipt.PurchaseDate);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithSmtpFailureShouldLogErrorWithoutRevertingStockAndReturnOrder()
        {
            int buyerId = 10;
            CreateOrderRequestDto request = CreateSampleOrderRequest();
            AtomicOrderResultDto atomicResult = CreateSampleAtomicResult();
            PaymentIntentResultDto stripeResult = CreateSamplePaymentIntentResult();

            SetupSuccessfulOrderAndReceiptDependencies(buyerId, request, atomicResult, stripeResult);

            var smtpFailure = new EmailDeliveryException(
                ErrorMessages.EmailDeliveryFailed,
                new SmtpProtocolException("SMTP connection closed unexpectedly."));

            _emailServiceMock
                .Setup(e => e.SendOrderReceiptEmailAsync(
                    It.IsAny<OrderReceiptEmailDto>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(smtpFailure);

            CreateOrderResponseDto response = await _service.CreateOrderAsync(buyerId, request);

            Assert.Equal(99, response.OrderId);
            Assert.Equal("TQ-A1B2C3D4E5F6", response.DeliveryCode);
            Assert.Equal(240.00m, response.TotalPaid);

            _orderRepositoryMock.Verify(
                r => r.RevertOrderStockAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
                Times.Never);

            _loggerMock.Verify(
                logger => logger.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((state, _) =>
                        string.Format("{0}", state).Contains("TQ-000099")),
                    smtpFailure,
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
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

            _emailServiceMock.Verify(
                e => e.SendOrderReceiptEmailAsync(
                    It.IsAny<OrderReceiptEmailDto>(),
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

            OrderPaymentFailedException exception = await Assert.ThrowsAsync<OrderPaymentFailedException>(
                () => _service.CreateOrderAsync(buyerId, request));

            Assert.Equal(ErrorMessages.OrderPaymentFailed, exception.Message);

            _orderRepositoryMock.Verify(
                r => r.RevertOrderStockAsync(
                    105,
                    "Tarjeta declinada en Stripe Sandbox.",
                    It.IsAny<CancellationToken>()),
                Times.Once);

            _emailServiceMock.Verify(
                e => e.SendOrderReceiptEmailAsync(
                    It.IsAny<OrderReceiptEmailDto>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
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

        [Fact]
        public async Task TestPreviewPhysicalDeliveryAsyncWithValidCodeShouldReturnBuyerAndPackagesSummary()
        {
            int producerId = 25;
            var request = new PreviewDeliveryRequestDto
            {
                DeliveryCode = "TQ-A1B2C3D4E5F6",
                BatchId = 4
            };
            var expected = new PreviewDeliveryResponseDto
            {
                OrderId = 99,
                BatchId = 4,
                BuyerId = 10,
                BuyerFullName = "Jorge Alemán Pastor",
                DeliveryCode = "TQ-A1B2C3D4E5F6",
                TotalPaid = 1870.00m,
                Packages = new List<DeliveryPackageSummaryDto>
                {
                    new() { PackageName = "Individual", Quantity = 1, UnitPrice = 150.00m, Subtotal = 150.00m }
                }
            };

            _deliveryReadRepositoryMock
                .Setup(r => r.PreviewPhysicalDeliveryAsync(
                    request.DeliveryCode,
                    producerId,
                    request.BatchId,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            PreviewDeliveryResponseDto result = await _service.PreviewPhysicalDeliveryAsync(producerId, request);

            Assert.Equal(99, result.OrderId);
            Assert.Equal("Jorge Alemán Pastor", result.BuyerFullName);
            Assert.Single(result.Packages);
        }

        [Fact]
        public async Task TestGetBatchConfirmedDeliveriesAsyncWithValidBatchShouldReturnDeliveriesList()
        {
            int batchId = 4;
            int producerId = 25;
            var expected = new BatchDeliveriesResponseDto
            {
                TotalPaidOrders = 5,
                DeliveredOrders = 2,
                Items = new List<ConfirmedDeliveryItemDto>
                {
                    new()
                    {
                        OrderId = 99,
                        BuyerId = 7,
                        BuyerFullName = "Rosa Motes",
                        TotalPaid = 1780.00m,
                        DeliveryValidationDate = DateTime.UtcNow
                    }
                }
            };

            _deliveryReadRepositoryMock
                .Setup(r => r.GetBatchConfirmedDeliveriesAsync(
                    batchId,
                    producerId,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            BatchDeliveriesResponseDto result = await _service.GetBatchConfirmedDeliveriesAsync(batchId, producerId);

            Assert.Equal(5, result.TotalPaidOrders);
            Assert.Equal(2, result.DeliveredOrders);
            Assert.Single(result.Items);
        }

        private void SetupSuccessfulOrderAndReceiptDependencies(
            int buyerId,
            CreateOrderRequestDto request,
            AtomicOrderResultDto atomicResult,
            PaymentIntentResultDto stripeResult)
        {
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

            _userRepositoryMock
                .Setup(u => u.GetUserProfileAsync(buyerId))
                .ReturnsAsync(new UserProfileDto
                {
                    Id = buyerId,
                    Email = "comprador@tequio.mx",
                    FirstName = "María",
                    PaternalLastName = "López",
                    MaternalLastName = "Pérez"
                });

            _batchRepositoryMock
                .Setup(b => b.GetBatchByIdAsync(request.BatchId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new BatchDetailResponseDto
                {
                    BatchId = request.BatchId,
                    BatchName = "Cosecha de Café",
                    DeliveryPointName = "Mercado Jáuregui",
                    DeliveryPointStreet = "Revolución",
                    DeliveryPointNumber = "120",
                    DeliveryPointNeighborhood = "Centro",
                    DeliveryPointCity = "Xalapa",
                    DeliveryPointZipCode = "91000",
                    DeliveryPointBusinessHours = "Sábados de 09:00 a 14:00",
                    Packages = new List<BatchPackageResponseDto>
                    {
                        new()
                        {
                            PackageId = 1,
                            BatchId = request.BatchId,
                            PackageName = "Bolsa de Café 1kg",
                            Price = 120.00m,
                            AvailableQuantity = 10
                        }
                    },
                    ProducerName = "Don José Hernández"
                });
        }

        private static CreateOrderRequestDto CreateSampleOrderRequest()
        {
            return new CreateOrderRequestDto
            {
                BatchId = 4,
                Packages = new List<OrderPackageItemDto>
                {
                    new() { PackageId = 1, Quantity = 2 }
                }
            };
        }

        private static AtomicOrderResultDto CreateSampleAtomicResult()
        {
            return new AtomicOrderResultDto
            {
                OrderId = 99,
                TotalPaid = 240.00m,
                DeliveryCode = "TQ-A1B2C3D4E5F6"
            };
        }

        private static PaymentIntentResultDto CreateSamplePaymentIntentResult()
        {
            return new PaymentIntentResultDto
            {
                PaymentIntentId = "pi_sandbox_123",
                ClientSecret = "pi_sandbox_123_secret_abc",
                Status = "requires_payment_method",
                Amount = 240.00m,
                Currency = "mxn"
            };
        }
    }
}