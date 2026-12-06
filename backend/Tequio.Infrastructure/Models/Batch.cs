namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>Batch</c> table for crowd-buying sales campaigns.
/// </summary>
public partial class Batch
{
    /// <summary>
    /// Gets or sets the primary key identifier of the batch.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the underlying <see cref="BaseProduct"/>.
    /// </summary>
    public int BaseProductId { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the producer <see cref="User"/> who published the batch.
    /// </summary>
    public int ProducerId { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the assigned physical <see cref="DeliveryPoint"/>.
    /// </summary>
    public int DeliveryPointId { get; set; }

    /// <summary>
    /// Gets or sets the public title of the batch campaign.
    /// </summary>
    public string BatchName { get; set; } = null!;

    /// <summary>
    /// Gets or sets the detailed description of the batch offering.
    /// </summary>
    public string Description { get; set; } = null!;

    /// <summary>
    /// Gets or sets the minimum number of package units required for the batch to be confirmed.
    /// </summary>
    public int MinimumGoal { get; set; }

    /// <summary>
    /// Gets or sets the UTC date and time when the batch stops accepting new orders.
    /// </summary>
    public DateTime Deadline { get; set; }

    /// <summary>
    /// Gets or sets the current lifecycle status of the batch (for example, Active, Confirmed, Failed, or Cancelled).
    /// </summary>
    public string Status { get; set; } = null!;

    /// <summary>
    /// Gets or sets the UTC timestamp when the batch was published.
    /// </summary>
    public DateTime PublicationDate { get; set; }

    /// <summary>
    /// Gets or sets the navigation reference to the associated <see cref="BaseProduct"/>.
    /// </summary>
    public virtual BaseProduct BaseProduct { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation reference to the assigned <see cref="DeliveryPoint"/>.
    /// </summary>
    public virtual DeliveryPoint DeliveryPoint { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="Order"/> records placed against this batch.
    /// </summary>
    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    /// <summary>
    /// Gets or sets the navigation collection of closed <see cref="Package"/> offerings belonging to this batch.
    /// </summary>
    public virtual ICollection<Package> Packages { get; set; } = new List<Package>();

    /// <summary>
    /// Gets or sets the navigation reference to the owner producer <see cref="User"/>.
    /// </summary>
    public virtual User Producer { get; set; } = null!;
}