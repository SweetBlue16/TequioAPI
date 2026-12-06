namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>Package</c> table for closed purchase packages within a batch.
/// </summary>
public partial class Package
{
    /// <summary>
    /// Gets or sets the primary key identifier of the package.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the parent crowd-buying batch.
    /// </summary>
    public int BatchId { get; set; }

    /// <summary>
    /// Gets or sets the display name of the closed package, unique within its parent batch.
    /// </summary>
    public string PackageName { get; set; } = null!;

    /// <summary>
    /// Gets or sets the description of the exact contents and presentation included in the package.
    /// </summary>
    public string Content { get; set; } = null!;

    /// <summary>
    /// Gets or sets the unit price of the package in Mexican pesos (MXN).
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Gets or sets the remaining available stock quantity for reservation.
    /// </summary>
    public int AvailableQuantity { get; set; }

    /// <summary>
    /// Gets or sets the navigation reference to the parent <see cref="Batch"/> entity.
    /// </summary>
    public virtual Batch Batch { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="OrderDetail"/> line items referencing this package.
    /// </summary>
    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
}