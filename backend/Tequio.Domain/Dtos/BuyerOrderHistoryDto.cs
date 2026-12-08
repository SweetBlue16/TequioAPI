namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents an order and its receipt information in the buyer's purchase history.
    /// </summary>
    public class BuyerOrderHistoryDto
    {
        /// <summary>Whether the confirmed campaign and settled payment allow PDF download.</summary>
        public bool ReceiptAvailable { get; set; }

        /// <summary>
        /// Unique identifier of the order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Identifier of the purchased batch.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Name of the purchased batch.
        /// </summary>
        public string BatchName { get; set; } = string.Empty;

        /// <summary>
        /// Base product name associated with the batch.
        /// </summary>
        public string BaseProductName { get; set; } = string.Empty;

        /// <summary>
        /// Full name of the producer who owns the batch.
        /// </summary>
        public string ProducerName { get; set; } = string.Empty;

        /// <summary>
        /// Name of the delivery point assigned to the batch.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Formatted address of the delivery point.
        /// </summary>
        public string DeliveryPointAddress { get; set; } = string.Empty;

        /// <summary>
        /// UTC timestamp when the order was registered.
        /// </summary>
        public DateTime TransactionDate { get; set; }

        /// <summary>
        /// Total amount paid for the order.
        /// </summary>
        public decimal TotalPaid { get; set; }

        /// <summary>
        /// Current payment status of the order.
        /// </summary>
        public string PaymentStatus { get; set; } = string.Empty;

        /// <summary>
        /// Stripe Sandbox payment reference token, if available.
        /// </summary>
        public string? PaymentReference { get; set; }

        /// <summary>
        /// Unique code used to claim the physical delivery.
        /// </summary>
        public string? DeliveryCode { get; set; }

        /// <summary>
        /// Current physical delivery status.
        /// </summary>
        public string DeliveryStatus { get; set; } = string.Empty;

        /// <summary>
        /// UTC timestamp when the producer validated physical delivery, if completed.
        /// </summary>
        public DateTime? DeliveryValidationDate { get; set; }

        /// <summary>
        /// Package line items included in the order.
        /// </summary>
        public List<OrderDetailResponseDto> Details { get; set; } = new();
    }
}