namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the hierarchical <c>ProductCategory</c> catalog table.
/// </summary>
public partial class ProductCategory
{
    /// <summary>
    /// Gets or sets the primary key identifier of the product category.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the optional foreign key referencing a parent <see cref="ProductCategory"/>
    /// for nested subcategories.
    /// </summary>
    public int? ParentCategoryId { get; set; }

    /// <summary>
    /// Gets or sets the display name of the product category.
    /// </summary>
    public string Name { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="BaseProduct"/> records assigned to this category.
    /// </summary>
    public virtual ICollection<BaseProduct> BaseProducts { get; set; } = new List<BaseProduct>();

    /// <summary>
    /// Gets or sets the navigation collection of child subcategories referencing this category as parent.
    /// </summary>
    public virtual ICollection<ProductCategory> InverseParentCategory { get; set; } = new List<ProductCategory>();

    /// <summary>
    /// Gets or sets the optional navigation reference to the parent <see cref="ProductCategory"/>.
    /// </summary>
    public virtual ProductCategory? ParentCategory { get; set; }
}