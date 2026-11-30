using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using System.Security.Claims;
using Tequio.Api.Controllers;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Batches
{
    /// <summary>
    /// Unit tests for <see cref="BatchController"/>.
    /// </summary>
    public class BatchControllerTest
    {
        private readonly Mock<IBatchService> _batchServiceMock;
        private readonly Mock<ILogger<BatchController>> _loggerMock;
        private readonly BatchController _controller;

        /// <summary>
        /// Initializes test dependencies and authenticated JWT context for <see cref="BatchControllerTest"/>.
        /// </summary>
        public BatchControllerTest()
        {
            _batchServiceMock = new Mock<IBatchService>();
            _loggerMock = new Mock<ILogger<BatchController>>();
            _controller = new BatchController(_batchServiceMock.Object, _loggerMock.Object);

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "7"),
                new("sub", "7"),
                new(ClaimTypes.Role, "Producer")
            };

            var identity = new ClaimsIdentity(claims, "TestAuth");
            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };
        }

        [Fact]
        public async Task TestCreateBatchWithValidRequestShouldReturnCreatedAtAction()
        {
            var request = new CreateBatchRequestDto
            {
                BaseProductId = 5,
                DeliveryPointId = 2,
                BatchName = "Lote Cafe",
                Description = "Descripcion de prueba",
                MinimumGoal = 5,
                Deadline = DateTime.UtcNow.AddDays(3),
                Packages =
                [
                    new CreateBatchPackageDto
                    {
                        PackageName = "Bolsa 500g",
                        Content = "Cafe molido",
                        Price = 150m,
                        AvailableQuantity = 10
                    }
                ]
            };

            _batchServiceMock
                .Setup(service => service.CreateBatchAsync(7, request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(42);

            IActionResult actionResult = await _controller.CreateBatchAsync(request);

            CreatedAtActionResult createdResult = Assert.IsType<CreatedAtActionResult>(actionResult);
            Assert.Equal(StatusCodes.Status201Created, createdResult.StatusCode);
            Assert.Equal(nameof(BatchController.GetBatchByIdAsync), createdResult.ActionName);
        }

        [Fact]
        public async Task TestCreateBatchWithInvalidPackagesShouldPropagateArgumentException()
        {
            var request = new CreateBatchRequestDto();

            _batchServiceMock
                .Setup(service => service.CreateBatchAsync(7, request, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new ArgumentException("El lote debe incluir al menos un paquete cerrado válido."));

            await Assert.ThrowsAsync<ArgumentException>(() => _controller.CreateBatchAsync(request));
        }

        [Fact]
        public async Task TestGetActiveBatchesWithQueryFilterShouldReturnOkResult()
        {
            var filter = new BatchQueryFilterDto { Search = "Cafe", Page = 1, PageSize = 10 };
            var expectedPage = new BatchPageResponseDto
            {
                Page = 1,
                PageSize = 10,
                TotalCount = 1,
                Items = [new BatchSummaryResponseDto { BatchId = 10, BatchName = "Lote Cafe" }]
            };

            _batchServiceMock
                .Setup(service => service.GetActiveBatchesAsync(filter, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expectedPage);

            IActionResult actionResult = await _controller.GetActiveBatchesAsync(filter);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            BatchPageResponseDto payload = Assert.IsType<BatchPageResponseDto>(okResult.Value);
            Assert.Equal(1, payload.TotalCount);
        }

        [Fact]
        public async Task TestGetBatchByIdWithExistingIdShouldReturnOkResult()
        {
            var detail = new BatchDetailResponseDto { BatchId = 10, BatchName = "Lote Cafe", GoalPercentage = 75m };

            _batchServiceMock
                .Setup(service => service.GetBatchByIdAsync(10, It.IsAny<CancellationToken>()))
                .ReturnsAsync(detail);

            IActionResult actionResult = await _controller.GetBatchByIdAsync(10);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            BatchDetailResponseDto payload = Assert.IsType<BatchDetailResponseDto>(okResult.Value);
            Assert.Equal(10, payload.BatchId);
        }

        [Fact]
        public async Task TestGetBatchByIdWithMissingIdShouldPropagateKeyNotFoundException()
        {
            _batchServiceMock
                .Setup(service => service.GetBatchByIdAsync(999, It.IsAny<CancellationToken>()))
                .ThrowsAsync(new KeyNotFoundException("El lote solicitado no existe o ya no está disponible."));

            await Assert.ThrowsAsync<KeyNotFoundException>(() => _controller.GetBatchByIdAsync(999));
        }

        [Fact]
        public async Task TestCloseBatchWithValidIdShouldReturnOkResult()
        {
            var closingResult = new BatchClosingResponseDto
            {
                BatchId = 10,
                BatchName = "Lote Cafe",
                PreviousStatus = "Active",
                NewStatus = "Confirmed",
                StatusChanged = true
            };

            _batchServiceMock
                .Setup(service => service.EvaluateBatchClosingAsync(10, It.IsAny<CancellationToken>()))
                .ReturnsAsync(closingResult);

            IActionResult actionResult = await _controller.CloseBatchAsync(10);

            OkObjectResult okResult = Assert.IsType<OkObjectResult>(actionResult);
            Assert.Equal(StatusCodes.Status200OK, okResult.StatusCode);
        }
    }
}