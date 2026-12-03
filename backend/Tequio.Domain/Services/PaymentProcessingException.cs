namespace Tequio.Domain.Services
{
    /// <summary>
    /// Exception thrown when the external payment provider rejects or cannot process an operation.
    /// </summary>
    public class PaymentProcessingException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PaymentProcessingException"/> class.
        /// </summary>
        /// <param name="message">User-friendly error message in Spanish.</param>
        /// <param name="innerException">Underlying provider exception.</param>
        public PaymentProcessingException(string message, Exception? innerException = null)
            : base(message, innerException)
        {
        }
    }
}