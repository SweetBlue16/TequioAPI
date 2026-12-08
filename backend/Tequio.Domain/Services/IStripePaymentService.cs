using Tequio.Domain.Dtos;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Contract for server-side payment processing operations through Stripe Sandbox.
    /// </summary>
    public interface IStripePaymentService
    {
        /// <summary>
        /// Creates a Stripe payment intent using a server-calculated amount without storing card data.
        /// </summary>
        /// <param name="amount">Total amount in major currency units calculated on the server.</param>
        /// <param name="currency">Optional ISO currency code. Defaults to configured currency when omitted.</param>
        /// <param name="metadata">Optional business metadata such as orderId or batchId.</param>
        /// <param name="cancellationToken">Token to cancel the asynchronous operation.</param>
        /// <returns>The created payment intent details including the client secret.</returns>
        Task<PaymentIntentResultDto> CreatePaymentIntentAsync(
            decimal amount,
            string? currency = null,
            IDictionary<string, string>? metadata = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves and verifies the current status of an existing payment intent from Stripe.
        /// </summary>
        /// <param name="paymentIntentId">Unique Stripe payment intent identifier.</param>
        /// <param name="cancellationToken">Token to cancel the asynchronous operation.</param>
        /// <returns>The confirmation status and user-friendly failure message if applicable.</returns>
        Task<PaymentConfirmationResultDto> ConfirmPaymentStatusAsync(
            string paymentIntentId,
            CancellationToken cancellationToken = default);
        /// <summary>Cancels a declined intent before any reservation can be released.</summary>
        Task<bool> CancelDeclinedIntentAsync(string intentId, CancellationToken cancellationToken);
    }
}