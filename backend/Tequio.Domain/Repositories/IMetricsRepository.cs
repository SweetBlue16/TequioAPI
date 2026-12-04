using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories
{
    /// <summary>
    /// Data access contract for analytical dashboard stored procedures.
    /// </summary>
    public interface IMetricsRepository
    {
        /// <summary>
        /// Retrieves consolidated KPIs and period/category breakdowns strictly for a specific producer.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="startDate">Optional inclusive start date filter.</param>
        /// <param name="endDate">Optional inclusive end date filter.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Structured producer dashboard metrics.</returns>
        Task<ProducerDashboardResponseDto> GetProducerDashboardAsync(
            int producerId,
            DateTime? startDate,
            DateTime? endDate,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves global platform KPIs, period/category breakdowns, and active user counts by role.
        /// </summary>
        /// <param name="startDate">Optional inclusive start date filter.</param>
        /// <param name="endDate">Optional inclusive end date filter.</param>
        /// <param name="categoryId">Optional product category filter.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Structured administrator dashboard metrics.</returns>
        Task<AdminDashboardResponseDto> GetAdminDashboardAsync(
            DateTime? startDate,
            DateTime? endDate,
            int? categoryId,
            CancellationToken cancellationToken = default);
    }
}