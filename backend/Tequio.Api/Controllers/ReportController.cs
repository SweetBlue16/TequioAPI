using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Controller exposing REST endpoints to download Excel delivery manifests and PDF sales reports.
    /// </summary>
    [ApiController]
    [Route("api/v1/reports")]
    public class ReportController : ControllerBase
    {
        private readonly IReportService _reportService;
        private readonly ILogger<ReportController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReportController"/> class.
        /// </summary>
        /// <param name="reportService">Report generation service.</param>
        /// <param name="logger">Controller logger.</param>
        public ReportController(IReportService reportService, ILogger<ReportController> logger)
        {
            _reportService = reportService;
            _logger = logger;
        }

        /// <summary>
        /// Downloads the Excel delivery manifest for the specified batch.
        /// </summary>
        /// <param name="batchId">Target batch identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Binary Excel file response with attachment headers.</returns>
        [HttpGet("manifest/{batchId:int}")]
        [Authorize(Roles = "Producer,Admin,MasterAdmin")]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DownloadDeliveryManifestAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            int userId = User.GetUserId();
            bool isAdmin = IsAdministrator();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El usuario {UserId} (admin: {IsAdmin}) solicitó el manifiesto Excel del lote {BatchId}.",
                    userId,
                    isAdmin,
                    batchId);
            }

            GeneratedReportFileDto report = await _reportService.GenerateDeliveryManifestExcelAsync(
                batchId,
                userId,
                isAdmin,
                cancellationToken);

            return File(report.Content, report.ContentType, report.FileName);
        }

        /// <summary>
        /// Downloads the PDF sales report filtered by optional date range and user scope.
        /// </summary>
        /// <param name="filter">Optional start and end date query parameters.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Binary PDF file response with attachment headers.</returns>
        [HttpGet("sales")]
        [Authorize(Roles = "Producer,Admin,MasterAdmin")]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> DownloadSalesReportAsync(
            [FromQuery] SalesReportFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            int userId = User.GetUserId();
            bool isAdmin = IsAdministrator();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El usuario {UserId} (admin: {IsAdmin}) solicitó el reporte de ventas en PDF.",
                    userId,
                    isAdmin);
            }

            GeneratedReportFileDto report = await _reportService.GenerateSalesReportPdfAsync(
                filter,
                userId,
                isAdmin,
                cancellationToken);

            return File(report.Content, report.ContentType, report.FileName);
        }

        /// <summary>
        /// Determines whether the authenticated principal holds an administrator role.
        /// </summary>
        private bool IsAdministrator()
        {
            return User.IsInRole("Admin") || User.IsInRole("MasterAdmin");
        }
    }
}