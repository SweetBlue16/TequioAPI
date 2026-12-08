namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents the verification result of a Stripe payment intent status.
    /// </summary>
    public class PaymentConfirmationResultDto
    {
        /// <summary>
        /// Unique identifier of the verified payment intent.
        /// </summary>
        public string PaymentIntentId { get; set; } = string.Empty;

        /// <summary>Stripe reported a card decline on a still-cancellable intent.</summary>
        public bool HasCardDecline { get; set; }

        /// <summary>Order reference assigned by the server when creating the intent.</summary>
        public string? OrderId { get; set; }

        /// <summary>Buyer reference assigned by the server when creating the intent.</summary>
        public string? BuyerId { get; set; }

        /// <summary>
        /// Current status reported by Stripe for the payment intent.
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// Indicates whether the payment was completed successfully.
        /// </summary>
        public bool IsSucceeded { get; set; }

        /// <summary>
        /// User-friendly explanation in Spanish when the payment has not succeeded.
        /// </summary>
        public string? FailureMessage { get; set; }
    }
}
