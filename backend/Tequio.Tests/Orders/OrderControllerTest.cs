using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;
using Tequio.Api.Controllers;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Orders
{
    /// <summary>
    /// Unit tests for <see cref="OrderController"/> endpoints and JWT claim extraction.
    /// </summary>
    public class OrderControllerTest
    {
        private readonly Mock<IOrderService> _orderServiceMock;
        private readonly Mock<ILogger<OrderController>> _loggerMock;
        private readonly OrderController _controller;

        /// <summary>
        /// Initializes test doubles and the controller under test.
        /// </summary>
        public OrderControllerTest()
        {
            _orderServiceMock = new Mock<IOrderService>();
            _loggerMock = new Mock<ILogger<OrderController>>();
            _loggerMock.Setup(log => log.IsEnabled(LogLevel.Information)).Returns(true);
            _controller = new OrderController(_orderServiceMock.Object, _loggerMock.Object);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithValidRequestShouldReturnCreatedResult()
        {
            SetAuthenticatedUser(10, "Buyer");

            var request = new CreateOrderRequestDto
            {
                BatchId = 4,
                Packages = new List<OrderPackageItemDto>
                {
                    new() { PackageId = 1, Quantity = 2 }
                }
            };

            var expected = new CreateOrderResponseDto
            {
                OrderId = 99,
                DeliveryCode = "TQ-A1B2C3D4E5F6",
                TotalPaid = 240.00m,
                ClientSecret = "pi_secret_123",
                PaymentStatus = "requires_payment_method",
                Message = "Tu orden se registró correctamente. Completa el pago para confirmar tu compra."
            };

            _orderServiceMock
                .Setup(s => s.CreateOrderAsync(10, request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            IActionResult actionResult = await _controller.CreateOrderAsync(request);

            CreatedResult createdResult = Assert.IsType<CreatedResult>(actionResult);
            Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
            CreateOrderResponseDto payload = Assert.IsType<CreateOrderResponseDto>(createdResult.Value);
            Assert.Equal(99, payload.OrderId);
        }

        [Fact]
        public async Task TestCreateOrderAsyncWithInsufficientStockShouldPropagateOrderConflictException()
        {
            SetAuthenticatedUser(10, "Buyer");

            var request = new CreateOrderRequestDto
            {
                BatchId = 4,
                Packages = new List<OrderPackageItemDto>
                {
                    new() { PackageId = 1, Quantity = 50 }
                }
            };

            _orderServiceMock
                .Setup(s => s.CreateOrderAsync(10, request, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OrderConflictException(ErrorMessages.InsufficientOrderStock));

            await Assert.ThrowsAsync<OrderConflictException>(() => _controller.CreateOrderAsync(request));
        }

        [Fact]
        public async Task TestGetMyOrdersAsyncWithAuthenticatedBuyerShouldReturnOkWithHistory()
        {
            SetAuthenticatedUser(10, "Buyer");

            var expectedOrders = new List<BuyerOrderHistoryDto>
            {
                new()
                {
                    OrderId = 99,
                    BatchName = "Cosecha de Café",
                    TotalPaid = 240.00m
                }
            };

            _orderServiceMock
                .Setup(s => s.GetBuyerOrdersAsync(10, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedOrders);

            IActionResult actionResult = await _controller.GetMyOrdersAsync();

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            List<BuyerOrderHistoryDto> payload = Assert.IsType<List<BuyerOrderHistoryDto>>(okResult.Value);
            Assert.Single(payload);
            Assert.Equal(99, payload[0].OrderId);
        }

        [Fact]
        public async Task TestValidateDeliveryAsyncWithValidCodeShouldReturnOkResult()
        {
            SetAuthenticatedUser(25, "Producer");

            var request = new ValidateDeliveryRequestDto { DeliveryCode = "TQ-A1B2C3D4E5F6" };
            var expected = new ValidateDeliveryResponseDto
            {
                OrderId = 99,
                DeliveryCode = "TQ-A1B2C3D4E5F6",
                DeliveryStatus = "Delivered",
                Message = "La entrega física se validó correctamente."
            };

            _orderServiceMock
                .Setup(s => s.ValidatePhysicalDeliveryAsync(25, request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            IActionResult actionResult = await _controller.ValidateDeliveryAsync(request);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            ValidateDeliveryResponseDto payload = Assert.IsType<ValidateDeliveryResponseDto>(okResult.Value);
            Assert.Equal("Delivered", payload.DeliveryStatus);
        }

        [Fact]
        public async Task TestValidateDeliveryAsyncWithInvalidCodeShouldPropagateKeyNotFoundException()
        {
            SetAuthenticatedUser(25, "Producer");

            var request = new ValidateDeliveryRequestDto { DeliveryCode = "TQ-INVALID0000" };

            _orderServiceMock
                .Setup(s => s.ValidatePhysicalDeliveryAsync(25, request, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException(ErrorMessages.DeliveryCodeNotFound));

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _controller.ValidateDeliveryAsync(request));
        }

        /// <summary>
        /// Assigns a simulated JWT ClaimsPrincipal to the controller HttpContext.
        /// </summary>
        private void SetAuthenticatedUser(int userId, string role)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role)
            };

            var identity = new ClaimsIdentity(claims, "TestAuth");
            var principal = new ClaimsPrincipal(identity);

            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal }
            };
        }
    }
}
