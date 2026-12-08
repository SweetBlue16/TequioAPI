using Tequio.Domain.Dtos;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Business service contract for generating downloadable Excel and PDF reports.
    /// </summary>
    public interface IReportService
    {
        /// <summary>Retrieves a receipt for an eligible order owned by the authenticated buyer.</summary>
        Task<GeneratedReportFileDto> GenerateBuyerReceiptAsync(int orderId, int buyerId, CancellationToken cancellationToken);

        /// <summary>
        /// Generates an Excel (.xlsx) delivery manifest for the specified batch.
        /// </summary>
        /// <param name="batchId">Target batch identifier.</param>
        /// <param name="userId">Authenticated user identifier extracted from JWT.</param>
        /// <param name="isAdmin">Indicates whether the user holds an administrator role.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Generated Excel report file metadata and bytes.</returns>
        Task<GeneratedReportFileDto> GenerateDeliveryManifestExcelAsync(
            int batchId,
            int userId,
            bool isAdmin,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Generates a PDF (.pdf) sales report filtered by optional date range and user scope.
        /// </summary>
        /// <param name="filter">Optional date range filter.</param>
        /// <param name="userId">Authenticated user identifier extracted from JWT.</param>
        /// <param name="isAdmin">Indicates whether the user holds an administrator role.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Generated PDF report file metadata and bytes.</returns>
        Task<GeneratedReportFileDto> GenerateSalesReportPdfAsync(
            SalesReportFilterDto? filter,
            int userId,
            bool isAdmin,
            CancellationToken cancellationToken = default);
    }
}