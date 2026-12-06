using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories
{
    /// <summary>
    /// Data access contract for read-only physical delivery preview and batch delivery history queries.
    /// </summary>
    public interface IDeliveryReadRepository
    {
        /// <summary>
        /// Previews a buyer's order and package breakdown for a delivery code without consuming it.
        /// </summary>
        /// <param name="deliveryCode">Delivery code presented by the buyer.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="batchId">Optional batch identifier to restrict validation to a specific batch.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Buyer and package breakdown for physical handover verification.</returns>
        Task<PreviewDeliveryResponseDto> PreviewPhysicalDeliveryAsync(
            string deliveryCode,
            int producerId,
            int? batchId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves confirmed physical deliveries and completion counters for a batch owned by the producer.
        /// </summary>
        /// <param name="batchId">Identifier of the batch to inspect.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Order completion counters and list of confirmed deliveries.</returns>
        Task<BatchDeliveriesResponseDto> GetBatchConfirmedDeliveriesAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default);
    }
}