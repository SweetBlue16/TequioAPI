namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>DeliveryPoint</c> table for shared physical pickup locations.
/// </summary>
public partial class DeliveryPoint
{
    /// <summary>
    /// Gets or sets the primary key identifier of the delivery point.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the physical delivery point.
    /// </summary>
    public string Name { get; set; } = null!;

    /// <summary>
    /// Gets or sets the street name of the delivery point address.
    /// </summary>
    public string Street { get; set; } = null!;

    /// <summary>
    /// Gets or sets the exterior street number of the delivery point address.
    /// </summary>
    public string Number { get; set; } = null!;

    /// <summary>
    /// Gets or sets the city or municipality name of the delivery point.
    /// </summary>
    public string City { get; set; } = null!;

    /// <summary>
    /// Gets or sets the postal code of the delivery point.
    /// </summary>
    public string ZipCode { get; set; } = null!;

    /// <summary>
    /// Gets or sets the neighborhood or district of the delivery point.
    /// </summary>
    public string Neighborhood { get; set; } = null!;

    /// <summary>
    /// Gets or sets optional landmark or access instructions to help buyers locate the pickup point.
    /// </summary>
    public string? References { get; set; }

    /// <summary>
    /// Gets or sets the operating schedule during which buyers can collect orders.
    /// </summary>
    public string BusinessHours { get; set; } = null!;

    /// <summary>
    /// Gets or sets the geographic latitude in decimal degrees.
    /// </summary>
    public decimal Latitude { get; set; }

    /// <summary>
    /// Gets or sets the geographic longitude in decimal degrees.
    /// </summary>
    public decimal Longitude { get; set; }

    /// <summary>
    /// Gets or sets the catalog identifier of the municipality where the delivery point is located.
    /// </summary>
    public int MunicipalityId { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the delivery point is active and selectable for new batches.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="Batch"/> campaigns assigned to this delivery point.
    /// </summary>
    public virtual ICollection<Batch> Batches { get; set; } = new List<Batch>();
}