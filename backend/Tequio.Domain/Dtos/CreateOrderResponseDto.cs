namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Response payload returned after reserving inventory and initializing Stripe payment.
    /// </summary>
    public class CreateOrderResponseDto
    {
        /// <summary>
        /// Unique identifier of the created order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Unique delivery code assigned to the buyer.
        /// </summary>
        public string DeliveryCode { get; set; } = string.Empty;

        /// <summary>
        /// Server-calculated total amount to be charged.
        /// </summary>
        public decimal TotalPaid { get; set; }

        /// <summary>
        /// Stripe Sandbox payment intent identifier.
        /// </summary>
        public string PaymentIntentId { get; set; } = string.Empty;

        /// <summary>
        /// Ephemeral Stripe client secret used by the frontend to finish checkout.
        /// </summary>
        public string ClientSecret { get; set; } = string.Empty;

        /// <summary>
        /// Current payment status reported by Stripe Sandbox.
        /// </summary>
        public string PaymentStatus { get; set; } = string.Empty;

        /// <summary>
        /// Confirmation message in Spanish for the buyer.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }
}