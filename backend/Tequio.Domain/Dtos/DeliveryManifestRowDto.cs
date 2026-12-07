namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a single package-level row returned by <c>USP_GetDeliveryManifest</c>
    /// for exporting an Excel batch delivery manifest.
    /// </summary>
    public class DeliveryManifestRowDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the batch.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Gets or sets the public title of the batch.
        /// </summary>
        public string BatchName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the current lifecycle status of the batch.
        /// </summary>
        public string BatchStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the UTC closing deadline of the batch.
        /// </summary>
        public DateTime BatchDeadline { get; set; }

        /// <summary>
        /// Gets or sets the minimum unit goal configured for the batch.
        /// </summary>
        public int BatchMinimumGoal { get; set; }

        /// <summary>
        /// Gets or sets the name of the base product associated with the batch.
        /// </summary>
        public string BaseProductName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the measurement unit of the base product.
        /// </summary>
        public string MeasurementUnit { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the identifier of the assigned physical delivery point.
        /// </summary>
        public int DeliveryPointId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the physical delivery point.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the formatted street address of the physical delivery point.
        /// </summary>
        public string DeliveryPointAddress { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the city or municipality where the delivery point is located.
        /// </summary>
        public string DeliveryPointCity { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional pickup operating hours of the delivery point.
        /// </summary>
        public string? DeliveryPointBusinessHours { get; set; }

        /// <summary>
        /// Gets or sets the user identifier of the producer who owns the batch.
        /// </summary>
        public int ProducerId { get; set; }

        /// <summary>
        /// Gets or sets the full display name of the producer.
        /// </summary>
        public string ProducerFullName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the contact email address of the producer.
        /// </summary>
        public string ProducerEmail { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional contact phone number of the producer.
        /// </summary>
        public string? ProducerPhoneNumber { get; set; }

        /// <summary>
        /// Gets or sets the unique numeric identifier of the buyer's order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Gets or sets the formatted folio identifying the order.
        /// </summary>
        public string OrderFolio { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user identifier of the buyer who placed the order.
        /// </summary>
        public int BuyerId { get; set; }

        /// <summary>
        /// Gets or sets the full display name of the buyer.
        /// </summary>
        public string BuyerFullName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the contact email address of the buyer.
        /// </summary>
        public string BuyerEmail { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional contact phone number of the buyer.
        /// </summary>
        public string? BuyerPhoneNumber { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when the order was registered.
        /// </summary>
        public DateTime TransactionDate { get; set; }

        /// <summary>
        /// Gets or sets the unique identifier of the order detail line item.
        /// </summary>
        public int OrderDetailId { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the purchased closed package.
        /// </summary>
        public int PackageId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the purchased closed package.
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the packaging description supplied by the producer.
        /// </summary>
        public string PackageContent { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the number of units of this package purchased in the order.
        /// </summary>
        public int Quantity { get; set; }

        /// <summary>
        /// Gets or sets the unit price applied to the package at checkout.
        /// </summary>
        public decimal UnitPrice { get; set; }

        /// <summary>
        /// Gets or sets the calculated monetary subtotal for this package line.
        /// </summary>
        public decimal LineSubtotal { get; set; }

        /// <summary>
        /// Gets or sets the total amount paid across the entire parent order.
        /// </summary>
        public decimal OrderTotalPaid { get; set; }

        /// <summary>
        /// Gets or sets the current payment status of the order.
        /// </summary>
        public string PaymentStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the current physical delivery status of the order.
        /// </summary>
        public string DeliveryStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional unique delivery code assigned to the buyer for physical handoff.
        /// </summary>
        public string? DeliveryCode { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when physical delivery was validated, if already handed off.
        /// </summary>
        public DateTime? DeliveryValidationDate { get; set; }
    }
}
