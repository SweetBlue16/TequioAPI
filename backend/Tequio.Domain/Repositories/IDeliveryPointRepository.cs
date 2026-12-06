using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories;

/// <summary>
/// Data access contract for stored procedures managing the shared catalog of physical delivery points.
/// </summary>
public interface IDeliveryPointRepository
{
    /// <summary>
    /// Retrieves a paginated slice of physical delivery points from the shared catalog.
    /// </summary>
    /// <param name="pageIndex">One-based page number to retrieve.</param>
    /// <param name="pageSize">Maximum number of delivery points returned per page.</param>
    /// <returns>Paginated collection of delivery points and total record count.</returns>
    Task<DeliveryPointPageDto> ListAsync(int pageIndex, int pageSize);

    /// <summary>
    /// Retrieves a single physical delivery point by its identifier.
    /// </summary>
    /// <param name="id">Unique identifier of the delivery point.</param>
    /// <returns>Delivery point details including address, schedule, coordinates, and active status.</returns>
    Task<DeliveryPointDto> GetAsync(int id);

    /// <summary>
    /// Creates a new physical delivery point or updates an existing one depending on whether an ID is supplied.
    /// </summary>
    /// <param name="id">Existing delivery point identifier for updates, or <see langword="null"/> to create a new record.</param>
    /// <param name="dto">Delivery point metadata, operating hours, and geographic coordinates.</param>
    /// <returns>Identifier of the created or updated delivery point.</returns>
    Task<int> SaveAsync(int? id, SaveDeliveryPointDto dto);

    /// <summary>
    /// Activates or logically deactivates a physical delivery point, enforcing active-batch restrictions on deactivation.
    /// </summary>
    /// <param name="id">Unique identifier of the delivery point.</param>
    /// <param name="isActive"><see langword="true"/> to activate the delivery point; <see langword="false"/> to deactivate it.</param>
    /// <returns>Task representing the asynchronous status update.</returns>
    Task SetStatusAsync(int id, bool isActive);
}