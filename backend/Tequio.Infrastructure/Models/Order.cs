namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>Order</c> table for buyer reservations, payments, and deliveries.
/// </summary>
public partial class Order
{
    /// <summary>
    /// Gets or sets the primary key identifier of the order.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the buyer <see cref="User"/> who placed the order.
    /// </summary>
    public int BuyerId { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the purchased <see cref="Batch"/>.
    /// </summary>
    public int BatchId { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the order was registered.
    /// </summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>
    /// Gets or sets the authoritative total amount calculated on the server in Mexican pesos (MXN).
    /// </summary>
    public decimal TotalPaid { get; set; }

    /// <summary>
    /// Gets or sets the current payment lifecycle status (for example, Pending, Paid, Failed, or Cancelled).
    /// </summary>
    public string PaymentStatus { get; set; } = null!;

    /// <summary>
    /// Gets or sets the optional Stripe Sandbox PaymentIntent reference associated with the order.
    /// </summary>
    public string? PaymentReference { get; set; }

    /// <summary>
    /// Gets or sets the unique alphanumeric code presented by the buyer to validate physical pickup.
    /// </summary>
    public string? DeliveryCode { get; set; }

    /// <summary>
    /// Gets or sets the current physical delivery status (for example, Pending or Delivered).
    /// </summary>
    public string DeliveryStatus { get; set; } = null!;

    /// <summary>
    /// Gets or sets the UTC timestamp when the producer validated and redeemed the delivery code, if completed.
    /// </summary>
    public DateTime? DeliveryValidationDate { get; set; }

    /// <summary>
    /// Gets or sets the navigation reference to the associated <see cref="Batch"/>.
    /// </summary>
    public virtual Batch Batch { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation reference to the buyer <see cref="User"/>.
    /// </summary>
    public virtual User Buyer { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="OrderDetail"/> package line items in this order.
    /// </summary>
    public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
}