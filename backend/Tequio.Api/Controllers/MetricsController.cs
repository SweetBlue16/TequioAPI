using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Exposes REST endpoints for role-scoped statistical dashboards for producers and administrators.
    /// </summary>
    [ApiController]
    [Route("api/v1/metrics")]
    [Produces("application/json")]
    public class MetricsController : ControllerBase
    {
        private readonly IMetricsService _metricsService;
        private readonly ILogger<MetricsController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="MetricsController"/> class.
        /// </summary>
        /// <param name="metricsService">Domain service computing aggregated sales and batch KPIs.</param>
        /// <param name="logger">Structured logger for dashboard queries.</param>
        public MetricsController(IMetricsService metricsService, ILogger<MetricsController> logger)
        {
            _metricsService = metricsService;
            _logger = logger;
        }

        /// <summary>
        /// Retrieves statistical dashboard metrics strictly isolated to the authenticated producer's batches and orders.
        /// </summary>
        /// <remarks>
        /// The producer identifier is extracted from the JWT token to prevent cross-producer data access.
        /// Returns <c>400 Bad Request</c> when <c>startDate</c> is later than <c>endDate</c>.
        /// </remarks>
        /// <param name="filter">Optional date range query parameters.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Producer KPIs, revenue totals, and chart series for the requested period.</returns>
        [HttpGet("producer")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(typeof(ProducerDashboardResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetProducerDashboardAsync(
            [FromQuery] MetricsDateFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó sus métricas estadísticas.",
                    producerId);
            }

            ProducerDashboardResponseDto result = await _metricsService.GetProducerDashboardAsync(
                producerId,
                filter,
                cancellationToken);

            return Ok(result);
        }

        /// <summary>
        /// Retrieves global platform statistical dashboard metrics for administrators and master administrators.
        /// </summary>
        /// <remarks>
        /// Aggregates revenue, active batches, user adoption, and category breakdowns across all producers.
        /// Returns <c>400 Bad Request</c> when the provided date range is invalid.
        /// </remarks>
        /// <param name="filter">Optional date range and category filter parameters.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Platform-wide KPIs and analytical breakdowns for the requested period.</returns>
        [HttpGet("admin")]
        [Authorize(Roles = "Admin,MasterAdmin")]
        [ProducesResponseType(typeof(AdminDashboardResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetAdminDashboardAsync(
            [FromQuery] MetricsDateFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            int adminId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El administrador {AdminId} solicitó las métricas globales de la plataforma.",
                    adminId);
            }

            AdminDashboardResponseDto result = await _metricsService.GetAdminDashboardAsync(
                filter,
                cancellationToken);

            return Ok(result);
        }
    }
}