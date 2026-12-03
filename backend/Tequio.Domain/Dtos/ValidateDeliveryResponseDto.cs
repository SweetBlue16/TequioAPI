namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Confirmation payload returned after a producer validates a physical delivery.
    /// </summary>
    public class ValidateDeliveryResponseDto
    {
        /// <summary>
        /// Identifier of the delivered order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Identifier of the batch associated with the order.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Identifier of the buyer who placed the order.
        /// </summary>
        public int BuyerId { get; set; }

        /// <summary>
        /// Burned delivery code that was validated.
        /// </summary>
        public string DeliveryCode { get; set; } = string.Empty;

        /// <summary>
        /// Updated delivery status of the order.
        /// </summary>
        public string DeliveryStatus { get; set; } = string.Empty;

        /// <summary>
        /// UTC timestamp when physical delivery was confirmed.
        /// </summary>
        public DateTime DeliveryValidationDate { get; set; }

        /// <summary>
        /// Confirmation message in Spanish for the producer.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }
}