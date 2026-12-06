using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos;

/// <summary>
/// Request payload for creating or updating a physical delivery point in the shared catalog.
/// Nullable coordinates are used so missing values are distinguished from <c>0</c> during validation.
/// </summary>
public class SaveDeliveryPointDto
{
    /// <summary>
    /// Gets or sets the unique display name of the delivery point within its municipality (up to 150 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo nombre del punto es obligatorio.")]
    [StringLength(150, ErrorMessage = "El campo nombre del punto permite hasta 150 caracteres.")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the street name of the physical location (up to 150 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo calle es obligatorio.")]
    [StringLength(150, ErrorMessage = "El campo calle permite hasta 150 caracteres.")]
    public string Street { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the exterior street number of the physical location (up to 50 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo número exterior es obligatorio.")]
    [StringLength(50, ErrorMessage = "El campo número exterior permite hasta 50 caracteres.")]
    public string Number { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the neighborhood or district of the delivery point (up to 100 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo colonia es obligatorio.")]
    [StringLength(100, ErrorMessage = "El campo colonia permite hasta 100 caracteres.")]
    public string Neighborhood { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the postal code of the delivery point (up to 20 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo código postal es obligatorio.")]
    [StringLength(20, ErrorMessage = "El campo código postal permite hasta 20 caracteres.")]
    public string ZipCode { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the city or municipality name of the delivery point (up to 100 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo municipio es obligatorio.")]
    [StringLength(100, ErrorMessage = "El campo municipio permite hasta 100 caracteres.")]
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the pickup operating schedule shown to buyers (up to 200 characters).
    /// </summary>
    [Required(ErrorMessage = "El campo horario es obligatorio.")]
    [StringLength(200, ErrorMessage = "El campo horario permite hasta 200 caracteres.")]
    public string BusinessHours { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets optional landmark or access instructions to help buyers locate the pickup point (up to 400 characters).
    /// </summary>
    [StringLength(400, ErrorMessage = "Las referencias permiten hasta 400 caracteres.")]
    public string? References { get; set; }

    /// <summary>
    /// Gets or sets the geographic latitude in decimal degrees (between -90 and 90).
    /// </summary>
    [Required(ErrorMessage = "La latitud es obligatoria.")]
    [Range(typeof(decimal), "-90", "90", ErrorMessage = "La latitud debe estar entre -90 y 90.")]
    public decimal? Latitude { get; set; }

    /// <summary>
    /// Gets or sets the geographic longitude in decimal degrees (between -180 and 180).
    /// </summary>
    [Required(ErrorMessage = "La longitud es obligatoria.")]
    [Range(typeof(decimal), "-180", "180", ErrorMessage = "La longitud debe estar entre -180 y 180.")]
    public decimal? Longitude { get; set; }

    /// <summary>
    /// Gets or sets the optional catalog identifier of the municipality associated with the delivery point.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = "Selecciona un municipio válido.")]
    public int? MunicipalityId { get; set; }
}

/// <summary>
/// Represents a persisted physical delivery point returned by catalog queries, including its active status.
/// </summary>
public sealed class DeliveryPointDto : SaveDeliveryPointDto
{
    /// <summary>
    /// Gets or sets the unique numeric identifier of the delivery point.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the delivery point is active and selectable for new batches.
    /// </summary>
    public bool IsActive { get; set; }
}

/// <summary>
/// Paginated response containing physical delivery points using one-based page indexing.
/// </summary>
/// <param name="Items">Read-only list of delivery points included in the current page.</param>
/// <param name="TotalCount">Total number of delivery points in the catalog.</param>
/// <param name="PageIndex">One-based index of the current page.</param>
/// <param name="PageSize">Maximum number of items returned per page.</param>
public sealed record DeliveryPointPageDto(
    IReadOnlyList<DeliveryPointDto> Items, int TotalCount, int PageIndex, int PageSize);