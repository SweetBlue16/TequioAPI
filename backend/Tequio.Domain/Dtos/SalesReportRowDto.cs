namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a single sales history row returned by <c>USP_GetSalesReport</c> for PDF report rendering.
    /// </summary>
    public class SalesReportRowDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Gets or sets the formatted order folio displayed in the sales report.
        /// </summary>
        public string OrderFolio { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the UTC timestamp when the order transaction was recorded.
        /// </summary>
        public DateTime TransactionDate { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the crowd-buying batch associated with the order.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the crowd-buying batch.
        /// </summary>
        public string BatchName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name of the base product linked to the batch.
        /// </summary>
        public string BaseProductName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user identifier of the producer who owns the batch.
        /// </summary>
        public int ProducerId { get; set; }

        /// <summary>
        /// Gets or sets the full display name of the producer.
        /// </summary>
        public string ProducerFullName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the full display name of the buyer who placed the order.
        /// </summary>
        public string BuyerFullName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name of the physical delivery point assigned to the batch.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the total number of package units included in the order.
        /// </summary>
        public int PackageCount { get; set; }

        /// <summary>
        /// Gets or sets the total amount paid for the order in Mexican pesos (MXN).
        /// </summary>
        public decimal TotalPaid { get; set; }

        /// <summary>
        /// Gets or sets the payment lifecycle status of the order.
        /// </summary>
        public string PaymentStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the physical delivery lifecycle status of the order.
        /// </summary>
        public string DeliveryStatus { get; set; } = string.Empty;
    }
}