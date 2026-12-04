using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Controller exposing REST endpoints for producer and administrator statistical dashboards.
    /// </summary>
    [ApiController]
    [Route("api/v1/metrics")]
    public class MetricsController : ControllerBase
    {
        private readonly IMetricsService _metricsService;
        private readonly ILogger<MetricsController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="MetricsController"/> class.
        /// </summary>
        /// <param name="metricsService">Metrics business service.</param>
        /// <param name="logger">Controller logger.</param>
        public MetricsController(IMetricsService metricsService, ILogger<MetricsController> logger)
        {
            _metricsService = metricsService;
            _logger = logger;
        }

        /// <summary>
        /// Retrieves statistical dashboard metrics strictly isolated for the authenticated producer.
        /// </summary>
        /// <param name="filter">Optional date range query parameters.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response containing producer KPIs and chart breakdowns.</returns>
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
        /// Retrieves global platform statistical dashboard metrics for administrators.
        /// </summary>
        /// <param name="filter">Optional date range and category query parameters.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response containing platform-wide KPIs and breakdowns.</returns>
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