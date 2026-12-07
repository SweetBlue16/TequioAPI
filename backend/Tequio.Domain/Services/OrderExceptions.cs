namespace Tequio.Domain.Services
{
    /// <summary>The authenticated producer does not own the delivery.</summary>
    public sealed class DeliveryOwnershipException(string message) : UnauthorizedAccessException(message);

    /// <summary>
    /// Exception thrown when an order or delivery operation violates a business state or stock rule.
    /// </summary>
    public class OrderConflictException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="OrderConflictException"/> class.
        /// </summary>
        /// <param name="message">User-facing conflict explanation in Spanish.</param>
        public OrderConflictException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Exception thrown when Stripe Sandbox rejects or fails to process an order payment.
    /// </summary>
    public class OrderPaymentFailedException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="OrderPaymentFailedException"/> class.
        /// </summary>
        /// <param name="message">User-facing payment error message in Spanish.</param>
        public OrderPaymentFailedException(string message)
            : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="OrderPaymentFailedException"/> class with an inner exception.
        /// </summary>
        /// <param name="message">User-facing payment error message in Spanish.</param>
        /// <param name="innerException">Underlying payment gateway exception.</param>
        public OrderPaymentFailedException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
