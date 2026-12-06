namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>BaseProduct</c> table for artisanal products registered by producers.
/// </summary>
public partial class BaseProduct
{
    /// <summary>
    /// Gets or sets the primary key identifier of the base product.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the producer <see cref="User"/> who owns this product.
    /// </summary>
    public int ProducerId { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the assigned <see cref="ProductCategory"/>.
    /// </summary>
    public int CategoryId { get; set; }

    /// <summary>
    /// Gets or sets the display name of the base product.
    /// </summary>
    public string Name { get; set; } = null!;

    /// <summary>
    /// Gets or sets a concise summary of the product's origin and characteristics.
    /// </summary>
    public string ShortDescription { get; set; } = null!;

    /// <summary>
    /// Gets or sets the optional public HTTPS URL of the product photograph.
    /// </summary>
    public string? ImageUrl { get; set; }

    /// <summary>
    /// Gets or sets the measurement unit used to quantify the product (for example, kg, liter, or piece).
    /// </summary>
    public string MeasurementUnit { get; set; } = null!;

    /// <summary>
    /// Gets or sets a value indicating whether the product is active and eligible for new crowd-buying batches.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="Batch"/> campaigns created for this base product.
    /// </summary>
    public virtual ICollection<Batch> Batches { get; set; } = new List<Batch>();

    /// <summary>
    /// Gets or sets the navigation reference to the product's <see cref="ProductCategory"/>.
    /// </summary>
    public virtual ProductCategory Category { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation reference to the owner producer <see cref="User"/>.
    /// </summary>
    public virtual User Producer { get; set; } = null!;
}