namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Encapsulates all data required to build and send an HTML order receipt email.
    /// </summary>
    public sealed class OrderReceiptEmailDto
    {
        /// <summary>
        /// Gets or sets the buyer email address.
        /// </summary>
        public string BuyerEmail { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the buyer full display name.
        /// </summary>
        public string BuyerName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the formatted order folio shown to the buyer.
        /// </summary>
        public string OrderFolio { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the full name of the producer who owns the purchased batch.
        /// </summary>
        public string ProducerName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the date when the purchase was confirmed.
        /// </summary>
        public DateTime PurchaseDate { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Gets or sets the list of purchased packages included in the order.
        /// </summary>
        public List<OrderReceiptPackageItemDto> Packages { get; set; } = new();

        /// <summary>
        /// Gets or sets the total amount paid for the order.
        /// </summary>
        public decimal TotalAmount { get; set; }

        /// <summary>
        /// Gets or sets the delivery point name.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the formatted delivery point street address.
        /// </summary>
        public string DeliveryPointAddress { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the delivery point business hours.
        /// </summary>
        public string DeliveryPointBusinessHours { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the unique physical delivery validation code.
        /// </summary>
        public string DeliveryCode { get; set; } = string.Empty;
    }

    /// <summary>
    /// Represents a single purchased package line inside an order receipt email.
    /// </summary>
    public sealed class OrderReceiptPackageItemDto
    {
        /// <summary>
        /// Gets or sets the display name of the purchased package.
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the quantity of units purchased.
        /// </summary>
        public int Quantity { get; set; }

        /// <summary>
        /// Gets or sets the calculated subtotal for this package line.
        /// </summary>
        public decimal Subtotal { get; set; }
    }
}