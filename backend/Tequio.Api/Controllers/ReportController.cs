using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Exposes REST endpoints to export Excel batch delivery manifests and PDF sales reports.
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
        /// <param name="reportService">Domain service generating Excel and PDF binary reports.</param>
        /// <param name="logger">Structured logger for report download operations.</param>
        public ReportController(IReportService reportService, ILogger<ReportController> logger)
        {
            _reportService = reportService;
            _logger = logger;
        }

        /// <summary>Downloads the authenticated buyer's receipt after campaign and payment confirmation.</summary>
        [HttpGet("receipts/{orderId:int:min(1)}")]
        [Authorize(Roles = "Buyer,Producer")]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DownloadReceiptAsync(int orderId, CancellationToken cancellationToken)
        {
            var report = await _reportService.GenerateBuyerReceiptAsync(orderId, User.GetUserId(), cancellationToken);
            return File(report.Content, report.ContentType, report.FileName);
        }

        /// <summary>
        /// Generates and downloads the Excel (<c>.xlsx</c>) delivery manifest for a specific batch.
        /// </summary>
        /// <remarks>
        /// Producers can only download manifests for batches they own; administrators and master
        /// administrators can download manifests for any batch. Returns a binary attachment with MIME type
        /// <c>application/vnd.openxmlformats-officedocument.spreadsheetml.sheet</c>.
        /// </remarks>
        /// <param name="batchId">Unique identifier of the target batch.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Binary Excel file response with download attachment headers.</returns>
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
        /// Generates and downloads a PDF (<c>.pdf</c>) sales report filtered by optional date range and role scope.
        /// </summary>
        /// <remarks>
        /// Producers receive a report scoped strictly to their own sales, whereas administrators and master
        /// administrators receive a platform-wide sales report. Returns a binary attachment with MIME type
        /// <c>application/pdf</c>.
        /// </remarks>
        /// <param name="filter">Optional start and end date query parameters.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Binary PDF file response with download attachment headers.</returns>
        [HttpGet("sales")]
        [Authorize(Roles = "Producer,Admin,MasterAdmin")]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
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