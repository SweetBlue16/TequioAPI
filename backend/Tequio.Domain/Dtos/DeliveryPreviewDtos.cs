using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload submitted by a producer to inspect a buyer's order before confirming physical delivery.
    /// </summary>
    public class PreviewDeliveryRequestDto
    {
        /// <summary>
        /// Unique delivery code presented by the buyer at pickup.
        /// </summary>
        [Required(ErrorMessage = "El código de entrega es obligatorio.")]
        [StringLength(
            50,
            MinimumLength = 3,
            ErrorMessage = "El código de entrega debe tener entre 3 y 50 caracteres.")]
        public string DeliveryCode { get; set; } = string.Empty;

        /// <summary>
        /// Optional batch identifier to verify that the delivery code belongs to the selected batch.
        /// </summary>
        public int? BatchId { get; set; }
    }

    /// <summary>
    /// Represents a closed package line item included in a delivery preview or confirmed handover record.
    /// </summary>
    public class DeliveryPackageSummaryDto
    {
        /// <summary>
        /// Display name of the closed package.
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Quantity of packages purchased in the order.
        /// </summary>
        public int Quantity { get; set; }

        /// <summary>
        /// Unit price of the package at purchase time.
        /// </summary>
        public decimal UnitPrice { get; set; }

        /// <summary>
        /// Computed subtotal for the package line item.
        /// </summary>
        public decimal Subtotal { get; set; }
    }

    /// <summary>
    /// Buyer and package breakdown returned when previewing a delivery code prior to final confirmation.
    /// </summary>
    public class PreviewDeliveryResponseDto
    {
        /// <summary>
        /// Unique identifier of the order associated with the delivery code.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Identifier of the batch to which the order belongs.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Unique identifier of the buyer who placed the order.
        /// </summary>
        public int BuyerId { get; set; }

        /// <summary>
        /// Full name of the buyer who placed the order.
        /// </summary>
        public string BuyerFullName { get; set; } = string.Empty;

        /// <summary>
        /// Normalized delivery code that was inspected.
        /// </summary>
        public string DeliveryCode { get; set; } = string.Empty;

        /// <summary>
        /// Total amount paid for the order.
        /// </summary>
        public decimal TotalPaid { get; set; }

        /// <summary>
        /// Closed package line items to be handed over to the buyer.
        /// </summary>
        public List<DeliveryPackageSummaryDto> Packages { get; set; } = [];
    }

    /// <summary>
    /// Represents a single confirmed physical delivery entry for a batch.
    /// </summary>
    public class ConfirmedDeliveryItemDto
    {
        /// <summary>
        /// Unique identifier of the delivered order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Unique identifier of the buyer who received the order.
        /// </summary>
        public int BuyerId { get; set; }

        /// <summary>
        /// Full name of the buyer.
        /// </summary>
        public string BuyerFullName { get; set; } = string.Empty;

        /// <summary>
        /// Total amount paid for the order.
        /// </summary>
        public decimal TotalPaid { get; set; }

        /// <summary>
        /// UTC timestamp when physical delivery was confirmed.
        /// </summary>
        public DateTime DeliveryValidationDate { get; set; }

        /// <summary>
        /// Summary of packages delivered in this order.
        /// </summary>
        public List<DeliveryPackageSummaryDto> Packages { get; set; } = [];
    }

    /// <summary>
    /// Paginated/aggregated confirmed physical deliveries and completion counters for a producer's batch.
    /// </summary>
    public class BatchDeliveriesResponseDto
    {
        /// <summary>
        /// Total number of paid orders associated with the batch.
        /// </summary>
        public int TotalPaidOrders { get; set; }

        /// <summary>
        /// Number of paid orders already marked as delivered.
        /// </summary>
        public int DeliveredOrders { get; set; }

        /// <summary>
        /// List of confirmed physical deliveries ordered from most recent to oldest.
        /// </summary>
        public List<ConfirmedDeliveryItemDto> Items { get; set; } = [];
    }
}