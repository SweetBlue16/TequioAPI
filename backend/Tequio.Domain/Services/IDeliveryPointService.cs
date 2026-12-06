using System.ComponentModel.DataAnnotations;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;

namespace Tequio.Domain.Services;

/// <summary>
/// Application service contract for querying and administering the shared physical delivery point catalog.
/// </summary>
public interface IDeliveryPointService
{
    /// <summary>
    /// Validates pagination bounds and retrieves a page of physical delivery points.
    /// </summary>
    /// <param name="pageIndex">One-based page number (must be at least 1).</param>
    /// <param name="pageSize">Maximum number of records per page (between 1 and 100 inclusive).</param>
    /// <returns>Paginated list of delivery points and total count.</returns>
    /// <exception cref="ArgumentException">Thrown when pagination bounds are outside allowed limits.</exception>
    Task<DeliveryPointPageDto> ListAsync(int pageIndex, int pageSize);

    /// <summary>
    /// Retrieves a single physical delivery point by its positive identifier.
    /// </summary>
    /// <param name="id">Unique identifier of the delivery point.</param>
    /// <returns>Delivery point details including address, operating hours, and coordinates.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="id"/> is less than 1.</exception>
    Task<DeliveryPointDto> GetAsync(int id);

    /// <summary>
    /// Validates data annotations and creates or updates a physical delivery point.
    /// </summary>
    /// <param name="id">Existing delivery point identifier for updates, or <see langword="null"/> to create a new record.</param>
    /// <param name="dto">Delivery point metadata, municipality, operating schedule, and coordinates.</param>
    /// <returns>Identifier of the persisted delivery point.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="id"/> is non-positive or any field in <paramref name="dto"/> fails validation.
    /// </exception>
    Task<int> SaveAsync(int? id, SaveDeliveryPointDto dto);

    /// <summary>
    /// Activates or logically deactivates an existing physical delivery point.
    /// </summary>
    /// <param name="id">Unique identifier of the delivery point.</param>
    /// <param name="isActive"><see langword="true"/> to activate; <see langword="false"/> to deactivate.</param>
    /// <returns>Task representing the asynchronous status update.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="id"/> is less than 1.</exception>
    Task SetStatusAsync(int id, bool isActive);
}

/// <summary>
/// Validates pagination bounds, positive identifiers, and Data Annotation constraints before
/// delegating delivery point persistence to <see cref="IDeliveryPointRepository"/>.
/// </summary>
/// <param name="repository">Repository executing delivery point stored procedures.</param>
public sealed class DeliveryPointService(IDeliveryPointRepository repository) : IDeliveryPointService
{
    /// <inheritdoc />
    public Task<DeliveryPointPageDto> ListAsync(int pageIndex, int pageSize)
    {
        if (pageIndex < 1 || pageSize < 1 || pageSize > 100)
        {
            throw new ArgumentException(ErrorMessages.DeliveryPointInvalidPagination);
        }

        return repository.ListAsync(pageIndex, pageSize);
    }

    /// <inheritdoc />
    public Task<DeliveryPointDto> GetAsync(int id)
    {
        ValidateId(id);
        return repository.GetAsync(id);
    }

    /// <inheritdoc />
    public Task<int> SaveAsync(int? id, SaveDeliveryPointDto dto)
    {
        if (id.HasValue)
        {
            ValidateId(id.Value);
        }

        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(dto, new ValidationContext(dto), errors, true))
        {
            throw new ArgumentException(string.Join(" ", errors.Select(error => error.ErrorMessage)));
        }

        return repository.SaveAsync(id, dto);
    }

    /// <inheritdoc />
    public Task SetStatusAsync(int id, bool isActive)
    {
        ValidateId(id);
        return repository.SetStatusAsync(id, isActive);
    }

    private static void ValidateId(int id)
    {
        if (id < 1)
        {
            throw new ArgumentException(ErrorMessages.InvalidPositiveId);
        }
    }
}