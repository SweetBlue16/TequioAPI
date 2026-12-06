namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>OrderDetail</c> table for individual package line items in an order.
/// </summary>
public partial class OrderDetail
{
    /// <summary>
    /// Gets or sets the primary key identifier of the order detail line item.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the parent <see cref="Order"/>.
    /// </summary>
    public int OrderId { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the purchased <see cref="Package"/>.
    /// </summary>
    public int PackageId { get; set; }

    /// <summary>
    /// Gets or sets the number of package units reserved in this line item.
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Gets or sets the unit price captured at the moment of order creation.
    /// </summary>
    public decimal UnitPrice { get; set; }

    /// <summary>
    /// Gets or sets the navigation reference to the parent <see cref="Order"/>.
    /// </summary>
    public virtual Order Order { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation reference to the purchased <see cref="Package"/>.
    /// </summary>
    public virtual Package Package { get; set; } = null!;
}