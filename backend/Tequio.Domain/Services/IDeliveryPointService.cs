using System.ComponentModel.DataAnnotations;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;

namespace Tequio.Domain.Services;

/// <summary>
/// Delivery point application contract.
/// </summary>
public interface IDeliveryPointService
{
    /// <summary>
    /// Lists delivery points using pagination parameters.
    /// </summary>
    Task<DeliveryPointPageDto> ListAsync(int pageIndex, int pageSize);

    /// <summary>
    /// Retrieves a single delivery point by its identifier.
    /// </summary>
    Task<DeliveryPointDto> GetAsync(int id);

    /// <summary>
    /// Creates or updates a delivery point after validating its fields.
    /// </summary>
    Task<int> SaveAsync(int? id, SaveDeliveryPointDto dto);

    /// <summary>
    /// Activates or deactivates a delivery point.
    /// </summary>
    Task SetStatusAsync(int id, bool isActive);
}

/// <summary>
/// Validates inputs before dispatching persistence to stored procedures.
/// </summary>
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