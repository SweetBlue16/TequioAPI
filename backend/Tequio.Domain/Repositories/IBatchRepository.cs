using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories
{
    /// <summary>
    /// Defines data access operations for active batches backed by SQL Server stored procedures.
    /// </summary>
    public interface IBatchRepository
    {
        /// <summary>
        /// Creates a new active batch with its closed packages.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="request">Batch creation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The identifier of the newly created batch.</returns>
        Task<int> CreateBatchAsync(
            int producerId,
            CreateBatchRequestDto request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves active and non-expired batches matching optional filter criteria.
        /// </summary>
        /// <param name="filter">Optional search, category, and delivery point filters.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of active batch summaries.</returns>
        Task<List<BatchSummaryResponseDto>> GetActiveBatchesAsync(
            BatchQueryFilterDto filter,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves full details and closed packages for a specific active batch.
        /// </summary>
        /// <param name="batchId">Batch identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Batch detail DTO, or null if not returned.</returns>
        Task<BatchDetailResponseDto?> GetBatchByIdAsync(
            int batchId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Updates an active batch owned by the producer and returns the refreshed batch detail.
        /// </summary>
        /// <param name="batchId">Batch identifier to update.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="dto">Updated batch and package data.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The updated batch detail including its packages.</returns>
        Task<BatchDetailResponseDto> UpdateBatchAsync(
            int batchId,
            int producerId,
            SaveBatchRequestDto dto,
            CancellationToken cancellationToken = default);
        
        /// <summary>
        /// Evaluates closing rules for a specific batch.
        /// </summary>
        /// <param name="batchId">Batch identifier to evaluate.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Closing evaluation result when a status transition occurred, or null if unchanged.</returns>
        Task<BatchClosingResponseDto?> EvaluateBatchClosingAsync(
            int batchId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves a paginated list of batches created by a specific producer.
        /// </summary>
        /// <param name="producerId">Producer identifier.</param>
        /// <param name="pageIndex">Zero-based page index.</param>
        /// <param name="pageSize">Maximum number of batches per page.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The paginated batch summaries and the total count of batches for the producer.</returns>
        Task<(List<BatchSummaryResponseDto> Batches, int TotalCount)> GetBatchesByProducerAsync(
            int producerId,
            int pageIndex,
            int pageSize,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Cancels an active batch owned by the specified producer if it has no paid or confirmed orders.
        /// </summary>
        /// <param name="batchId">Batch identifier to cancel.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task CancelBatchAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default);
    }
}