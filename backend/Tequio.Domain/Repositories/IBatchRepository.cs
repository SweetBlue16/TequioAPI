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
        /// Evaluates closing rules for a specific batch.
        /// </summary>
        /// <param name="batchId">Batch identifier to evaluate.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Closing evaluation result when a status transition occurred, or null if unchanged.</returns>
        Task<BatchClosingResponseDto?> EvaluateBatchClosingAsync(
            int batchId,
            CancellationToken cancellationToken = default);
    }
}