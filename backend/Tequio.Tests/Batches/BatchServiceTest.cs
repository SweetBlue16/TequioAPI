using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Batches
{
    /// <summary>
    /// Unit tests for <see cref="BatchService"/>.
    /// </summary>
    public class BatchServiceTest
    {
        private readonly Mock<IBatchRepository> _batchRepositoryMock;
        private readonly BatchService _batchService;

        /// <summary>
        /// Initializes test dependencies for <see cref="BatchServiceTest"/>.
        /// </summary>
        public BatchServiceTest()
        {
            _batchRepositoryMock = new Mock<IBatchRepository>();
            var loggerMock = new Mock<ILogger<BatchService>>();
            _batchService = new BatchService(_batchRepositoryMock.Object, loggerMock.Object);
        }

        [Fact]
        public async Task TestCreateBatchWithValidDataShouldReturnBatchId()
        {
            var request = BuildValidCreateRequest();
            _batchRepositoryMock
                .Setup(repo => repo.CreateBatchAsync(7, request, It.IsAny<CancellationToken>()))
                .ReturnsAsync(101);

            int batchId = await _batchService.CreateBatchAsync(7, request);

            Assert.Equal(101, batchId);
            _batchRepositoryMock.Verify(
                repo => repo.CreateBatchAsync(7, request, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task TestCreateBatchWithEmptyPackagesShouldThrowArgumentException()
        {
            var request = BuildValidCreateRequest();
            request.Packages = [];

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _batchService.CreateBatchAsync(7, request));

            Assert.Contains("al menos un paquete", exception.Message);
            _batchRepositoryMock.Verify(
                repo => repo.CreateBatchAsync(It.IsAny<int>(), It.IsAny<CreateBatchRequestDto>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task TestCreateBatchWithDuplicatePackageNamesShouldThrowArgumentException()
        {
            var request = BuildValidCreateRequest();
            request.Packages =
            [
                new CreateBatchPackageDto
                {
                    PackageName = "Bolsa 500g",
                    Content = "Cafe molido",
                    Price = 180m,
                    AvailableQuantity = 5
                },
                new CreateBatchPackageDto
                {
                    PackageName = "  bolsa 500g  ",
                    Content = "Cafe en grano",
                    Price = 190m,
                    AvailableQuantity = 5
                }
            ];

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _batchService.CreateBatchAsync(7, request));

            Assert.Contains("nombre diferente", exception.Message);
        }

        [Fact]
        public async Task TestGetActiveBatchesWithFiltersAndPagingShouldReturnPagedResult()
        {
            var filter = new BatchQueryFilterDto
            {
                Search = "Cafe",
                CategoryId = 2,
                DeliveryPointId = 3,
                Page = 2,
                PageSize = 2
            };

            var summaries = new List<BatchSummaryResponseDto>
            {
                new() { BatchId = 1, BatchName = "Lote 1", GoalPercentage = 20.00m },
                new() { BatchId = 2, BatchName = "Lote 2", GoalPercentage = 40.00m },
                new() { BatchId = 3, BatchName = "Lote 3", GoalPercentage = 60.00m }
            };

            _batchRepositoryMock
                .Setup(repo => repo.GetActiveBatchesAsync(filter, It.IsAny<CancellationToken>()))
                .ReturnsAsync(summaries);

            BatchPageResponseDto result = await _batchService.GetActiveBatchesAsync(filter);

            Assert.Equal(2, result.Page);
            Assert.Equal(2, result.PageSize);
            Assert.Equal(3, result.TotalCount);
            Assert.Single(result.Items);
            Assert.Equal(3, result.Items[0].BatchId);
        }

        [Fact]
        public async Task TestGetBatchesByProducerWithValidParametersShouldReturnPagedResult()
        {
            var batches = new List<BatchSummaryResponseDto>
            {
                new() { BatchId = 10, BatchName = "Lote Café", ProducerId = 7 },
                new() { BatchId = 11, BatchName = "Lote Miel", ProducerId = 7 }
            };

            _batchRepositoryMock
                .Setup(repo => repo.GetBatchesByProducerAsync(7, 1, 2, It.IsAny<CancellationToken>()))
                .ReturnsAsync((batches, 5));

            BatchPageResponseDto result = await _batchService.GetBatchesByProducerAsync(
                producerId: 7,
                page: 2,
                pageSize: 2);

            Assert.Equal(
                new { Page = 2, PageSize = 2, TotalCount = 5, ItemCount = 2 },
                new { result.Page, result.PageSize, result.TotalCount, ItemCount = result.Items.Count });
            Assert.Equal(batches, result.Items);
            _batchRepositoryMock.Verify(
                repo => repo.GetBatchesByProducerAsync(7, 1, 2, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task TestGetBatchesByProducerWithInvalidProducerIdShouldThrowUnauthorizedAccessException(int invalidProducerId)
        {
            UnauthorizedAccessException exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => _batchService.GetBatchesByProducerAsync(invalidProducerId));

            Assert.Equal(ErrorMessages.BatchProducerUnauthorized, exception.Message);
            _batchRepositoryMock.Verify(
                repo => repo.GetBatchesByProducerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        public async Task TestGetBatchesByProducerWithInvalidPageShouldThrowArgumentException(int invalidPage)
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _batchService.GetBatchesByProducerAsync(producerId: 7, page: invalidPage, pageSize: 10));

            Assert.Equal(ErrorMessages.NegativePageNumber, exception.Message);
            _batchRepositoryMock.Verify(
                repo => repo.GetBatchesByProducerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        [InlineData(101)]
        public async Task TestGetBatchesByProducerWithInvalidPageSizeShouldThrowArgumentException(int invalidPageSize)
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _batchService.GetBatchesByProducerAsync(producerId: 7, page: 1, pageSize: invalidPageSize));

            Assert.Equal(ErrorMessages.InvalidPageSizeRange, exception.Message);
            _batchRepositoryMock.Verify(
                repo => repo.GetBatchesByProducerAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public async Task TestGetBatchByIdWithExistingBatchShouldReturnDetail()
        {
            var expected = new BatchDetailResponseDto
            {
                BatchId = 15,
                BatchName = "Lote Cafe Coatepec",
                GoalPercentage = 50.00m,
                Packages =
                [
                    new BatchPackageResponseDto
                    {
                        PackageId = 1,
                        BatchId = 15,
                        PackageName = "Bolsa 500g",
                        Price = 180m,
                        AvailableQuantity = 10
                    }
                ]
            };

            _batchRepositoryMock
                .Setup(repo => repo.GetBatchByIdAsync(15, It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            BatchDetailResponseDto result = await _batchService.GetBatchByIdAsync(15);

            Assert.Equal(15, result.BatchId);
            Assert.Equal(50.00m, result.GoalPercentage);
            Assert.Single(result.Packages);
        }

        [Fact]
        public async Task TestGetBatchByIdWithMissingBatchShouldThrowKeyNotFoundException()
        {
            _batchRepositoryMock
                .Setup(repo => repo.GetBatchByIdAsync(999, It.IsAny<CancellationToken>()))
                .ReturnsAsync((BatchDetailResponseDto?)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _batchService.GetBatchByIdAsync(999));
        }

        [Fact]
        public async Task TestEvaluateBatchClosingWithExpiredGoalMetShouldReturnConfirmedResult()
        {
            var closingDto = new BatchClosingResponseDto
            {
                BatchId = 20,
                BatchName = "Lote Miel",
                PreviousStatus = "Active",
                NewStatus = "Confirmed",
                MinimumGoal = 10,
                SoldQuantity = 10,
                TotalAvailableQuantity = 0,
                EvaluatedAtUtc = DateTime.UtcNow,
                StatusChanged = true
            };

            _batchRepositoryMock
                .Setup(repo => repo.EvaluateBatchClosingAsync(20, It.IsAny<CancellationToken>()))
                .ReturnsAsync(closingDto);

            BatchClosingResponseDto result = await _batchService.EvaluateBatchClosingAsync(20);

            Assert.True(result.StatusChanged);
            Assert.Equal("Confirmed", result.NewStatus);
        }
        
        [Fact]
        public async Task TestCancelBatchWithValidIdsShouldInvokeRepository()
        {
            _batchRepositoryMock
                .Setup(repo => repo.CancelBatchAsync(15, 7, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            await _batchService.CancelBatchAsync(batchId: 15, producerId: 7);

            _batchRepositoryMock.Verify(
                repo => repo.CancelBatchAsync(15, 7, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task TestCancelBatchWithInvalidProducerIdShouldThrowUnauthorizedAccessException(int invalidProducerId)
        {
            UnauthorizedAccessException exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => _batchService.CancelBatchAsync(batchId: 15, producerId: invalidProducerId));

            Assert.Equal(ErrorMessages.BatchProducerUnauthorized, exception.Message);
            _batchRepositoryMock.Verify(
                repo => repo.CancelBatchAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-10)]
        public async Task TestCancelBatchWithInvalidBatchIdShouldThrowArgumentException(int invalidBatchId)
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _batchService.CancelBatchAsync(batchId: invalidBatchId, producerId: 7));

            Assert.Equal(ErrorMessages.InvalidBatchId, exception.Message);
            _batchRepositoryMock.Verify(
                repo => repo.CancelBatchAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        private static CreateBatchRequestDto BuildValidCreateRequest()
        {
            return new CreateBatchRequestDto
            {
                BaseProductId = 5,
                DeliveryPointId = 2,
                BatchName = "Lote Cafe Altura",
                Description = "Cosecha organica de temporada",
                MinimumGoal = 8,
                Deadline = DateTime.UtcNow.AddDays(5),
                Packages =
                [
                    new CreateBatchPackageDto
                    {
                        PackageName = "Bolsa 500g",
                        Content = "500g cafe molido",
                        Price = 180.00m,
                        AvailableQuantity = 5
                    },
                    new CreateBatchPackageDto
                    {
                        PackageName = "Bolsa 1kg",
                        Content = "1kg cafe en grano",
                        Price = 340.00m,
                        AvailableQuantity = 5
                    }
                ]
            };
        }
    }
}