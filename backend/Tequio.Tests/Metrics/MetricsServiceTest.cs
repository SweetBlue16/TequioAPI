using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Domain.Services;
using Xunit;

namespace Tequio.Tests.Metrics
{
    /// <summary>
    /// Unit tests for <see cref="MetricsService"/>.
    /// </summary>
    public class MetricsServiceTest
    {
        private readonly Mock<IMetricsRepository> _metricsRepositoryMock;
        private readonly Mock<ILogger<MetricsService>> _loggerMock;
        private readonly MetricsService _metricsService;

        /// <summary>
        /// Initializes a new instance of the <see cref="MetricsServiceTest"/> class.
        /// </summary>
        public MetricsServiceTest()
        {
            _metricsRepositoryMock = new Mock<IMetricsRepository>();
            _loggerMock = new Mock<ILogger<MetricsService>>();
            _metricsService = new MetricsService(_metricsRepositoryMock.Object, _loggerMock.Object);
        }

        /// <summary>
        /// Verifies producer dashboard retrieval forwards the exact authenticated producer identifier.
        /// </summary>
        [Fact]
        public async Task TestGetProducerDashboardWithValidFilterShouldReturnMetrics()
        {
            int producerId = 42;
            MetricsDateFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31)
            };

            ProducerDashboardResponseDto expected = new()
            {
                ProducerId = producerId,
                Summary = new ProducerKpiSummaryDto
                {
                    ConfirmedRevenue = 1500.00m,
                    PaidOrderCount = 5,
                    SoldPackageCount = 12,
                    TotalBatchCount = 3,
                    ActiveBatchCount = 1,
                    ConfirmedBatchCount = 2,
                    CancelledBatchCount = 0
                }
            };

            _metricsRepositoryMock
                .Setup(repo => repo.GetProducerDashboardAsync(
                    producerId,
                    filter.StartDate,
                    filter.EndDate,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            ProducerDashboardResponseDto result = await _metricsService.GetProducerDashboardAsync(
                producerId,
                filter,
                CancellationToken.None);

            Assert.Equal(producerId, result.ProducerId);
            Assert.Equal(1500.00m, result.Summary.ConfirmedRevenue);
            _metricsRepositoryMock.Verify(
                repo => repo.GetProducerDashboardAsync(
                    producerId,
                    filter.StartDate,
                    filter.EndDate,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        /// <summary>
        /// Verifies producer dashboard throws ArgumentException when startDate is greater than endDate.
        /// </summary>
        [Fact]
        public async Task TestGetProducerDashboardWithInvalidDateRangeShouldThrowArgumentException()
        {
            MetricsDateFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 6, 15),
                EndDate = new DateTime(2026, 6, 1)
            };

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _metricsService.GetProducerDashboardAsync(10, filter, CancellationToken.None));

            Assert.Equal(ErrorMessages.InvalidMetricsDateRange, exception.Message);
            _metricsRepositoryMock.Verify(
                repo => repo.GetProducerDashboardAsync(
                    It.IsAny<int>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        /// <summary>
        /// Verifies producer dashboard throws ArgumentException when producerId is not positive.
        /// </summary>
        [Fact]
        public async Task TestGetProducerDashboardWithInvalidProducerIdShouldThrowArgumentException()
        {
            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _metricsService.GetProducerDashboardAsync(0, new MetricsDateFilterDto(), CancellationToken.None));

            Assert.Equal(ErrorMessages.InvalidMetricsProducerId, exception.Message);
        }

        /// <summary>
        /// Verifies admin dashboard retrieval succeeds and returns platform-wide metrics.
        /// </summary>
        [Fact]
        public async Task TestGetAdminDashboardWithValidFilterShouldReturnGlobalMetrics()
        {
            MetricsDateFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31),
                CategoryId = 2
            };

            AdminDashboardResponseDto expected = new()
            {
                Summary = new AdminKpiSummaryDto
                {
                    ConfirmedTransactionVolume = 25000.00m,
                    TotalOrderCount = 80,
                    PaidOrderCount = 75,
                    TotalActiveUserCount = 120
                }
            };

            _metricsRepositoryMock
                .Setup(repo => repo.GetAdminDashboardAsync(
                    filter.StartDate,
                    filter.EndDate,
                    filter.CategoryId,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(expected);

            AdminDashboardResponseDto result = await _metricsService.GetAdminDashboardAsync(
                filter,
                CancellationToken.None);

            Assert.Equal(25000.00m, result.Summary.ConfirmedTransactionVolume);
            Assert.Equal(120, result.Summary.TotalActiveUserCount);
            _metricsRepositoryMock.Verify(
                repo => repo.GetAdminDashboardAsync(
                    filter.StartDate,
                    filter.EndDate,
                    filter.CategoryId,
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        /// <summary>
        /// Verifies admin dashboard throws ArgumentException when startDate is greater than endDate.
        /// </summary>
        [Fact]
        public async Task TestGetAdminDashboardWithInvalidDateRangeShouldThrowArgumentException()
        {
            MetricsDateFilterDto filter = new()
            {
                StartDate = new DateTime(2026, 10, 10),
                EndDate = new DateTime(2026, 10, 1)
            };

            ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
                () => _metricsService.GetAdminDashboardAsync(filter, CancellationToken.None));

            Assert.Equal(ErrorMessages.InvalidMetricsDateRange, exception.Message);
            _metricsRepositoryMock.Verify(
                repo => repo.GetAdminDashboardAsync(
                    It.IsAny<DateTime?>(),
                    It.IsAny<DateTime?>(),
                    It.IsAny<int?>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}