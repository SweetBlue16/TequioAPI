using Microsoft.Extensions.Logging;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Business service contract for producer and administrator dashboard statistics.
    /// </summary>
    public interface IMetricsService
    {
        /// <summary>
        /// Validates filter inputs and retrieves dashboard metrics isolated for the authenticated producer.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier extracted from JWT.</param>
        /// <param name="filter">Optional date range filter.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Producer dashboard KPIs and chart breakdown.</returns>
        Task<ProducerDashboardResponseDto> GetProducerDashboardAsync(
            int producerId,
            MetricsDateFilterDto? filter,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates filter inputs and retrieves platform-wide dashboard metrics for administrators.
        /// </summary>
        /// <param name="filter">Optional date range and category filter.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Administrator dashboard global KPIs and breakdowns.</returns>
        Task<AdminDashboardResponseDto> GetAdminDashboardAsync(
            MetricsDateFilterDto? filter,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Orchestrates validation and data retrieval for producer and administrator dashboards.
    /// </summary>
    public class MetricsService : IMetricsService
    {
        private readonly IMetricsRepository _metricsRepository;
        private readonly ILogger<MetricsService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="MetricsService"/> class.
        /// </summary>
        /// <param name="metricsRepository">Metrics data repository.</param>
        /// <param name="logger">Service logger.</param>
        public MetricsService(IMetricsRepository metricsRepository, ILogger<MetricsService> logger)
        {
            _metricsRepository = metricsRepository;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<ProducerDashboardResponseDto> GetProducerDashboardAsync(
            int producerId,
            MetricsDateFilterDto? filter,
            CancellationToken cancellationToken = default)
        {
            if (producerId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidMetricsProducerId);
            }

            ValidateDateRange(filter?.StartDate, filter?.EndDate);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Consultando métricas del dashboard para el productor {ProducerId} (inicio: {StartDate}, fin: {EndDate}).",
                    producerId,
                    filter?.StartDate,
                    filter?.EndDate);
            }

            return await _metricsRepository.GetProducerDashboardAsync(
                producerId,
                filter?.StartDate,
                filter?.EndDate,
                cancellationToken);
        }

        /// <inheritdoc />
        public async Task<AdminDashboardResponseDto> GetAdminDashboardAsync(
            MetricsDateFilterDto? filter,
            CancellationToken cancellationToken = default)
        {
            ValidateDateRange(filter?.StartDate, filter?.EndDate);

            if (filter?.CategoryId is <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidMetricsCategoryId);
            }

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Consultando métricas globales del dashboard administrativo (inicio: {StartDate}, fin: {EndDate}, categoría: {CategoryId}).",
                    filter?.StartDate,
                    filter?.EndDate,
                    filter?.CategoryId);
            }

            return await _metricsRepository.GetAdminDashboardAsync(
                filter?.StartDate,
                filter?.EndDate,
                filter?.CategoryId,
                cancellationToken);
        }

        /// <summary>
        /// Validates that the start date does not occur after the end date when both are provided.
        /// </summary>
        private static void ValidateDateRange(DateTime? startDate, DateTime? endDate)
        {
            if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
            {
                throw new ArgumentException(ErrorMessages.InvalidMetricsDateRange);
            }
        }
    }
}