using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories
{
    /// <summary>
    /// Data access contract for report generation stored procedures.
    /// </summary>
    public interface IReportRepository
    {
        /// <summary>Retrieves a receipt for an eligible order owned by the authenticated buyer.</summary>
        Task<BuyerReceiptData?> GetBuyerReceiptAsync(int orderId, int buyerId, CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves delivery manifest rows for a specific batch via USP_GetDeliveryManifest.
        /// </summary>
        /// <param name="batchId">Target batch identifier.</param>
        /// <param name="producerId">Producer identifier when caller is not an administrator.</param>
        /// <param name="isAdmin">Indicates whether the caller holds an administrator role.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Ordered list of delivery manifest rows.</returns>
        Task<IReadOnlyList<DeliveryManifestRowDto>> GetDeliveryManifestAsync(
            int batchId,
            int? producerId,
            bool isAdmin,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves filtered sales history rows via USP_GetSalesReport.
        /// </summary>
        /// <param name="startDate">Optional inclusive start date filter.</param>
        /// <param name="endDate">Optional inclusive end date filter.</param>
        /// <param name="producerId">Producer identifier when caller is not an administrator.</param>
        /// <param name="isAdmin">Indicates whether the caller holds an administrator role.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Ordered list of sales report rows.</returns>
        Task<IReadOnlyList<SalesReportRowDto>> GetSalesReportAsync(
            DateTime? startDate,
            DateTime? endDate,
            int? producerId,
            bool isAdmin,
            CancellationToken cancellationToken = default);
    }
}