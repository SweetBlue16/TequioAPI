using Tequio.Domain.Dtos;

namespace Tequio.Domain.Repositories
{
    /// <summary>
    /// Data access contract for order, stock reservation, and physical delivery stored procedures.
    /// </summary>
    public interface IOrderRepository
    {
        /// <summary>
        /// Atomically validates stock, deducts inventory, creates the order, and generates a delivery code.
        /// </summary>
        /// <param name="buyerId">Authenticated buyer identifier.</param>
        /// <param name="request">Order creation payload containing batch and package quantities.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The created order identifier, server-calculated total, and delivery code.</returns>
        Task<AtomicOrderResultDto> CreateOrderAtomicAsync(
            int buyerId,
            CreateOrderRequestDto request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Restores reserved package stock and marks the order and payment as failed.
        /// </summary>
        /// <param name="orderId">Identifier of the order to revert.</param>
        /// <param name="failureReason">Reason describing why payment failed or was rejected.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task RevertOrderStockAsync(
            int orderId,
            string? failureReason,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the complete order history and receipt details for the authenticated buyer.
        /// </summary>
        /// <param name="buyerId">Authenticated buyer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of orders with their corresponding package line items.</returns>
        Task<List<BuyerOrderHistoryDto>> GetOrdersByBuyerAsync(
            int buyerId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates and burns a delivery code for a batch owned by the authenticated producer.
        /// </summary>
        /// <param name="deliveryCode">Delivery code presented by the buyer.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Confirmed physical delivery validation details.</returns>
        Task<ValidateDeliveryResponseDto> ValidatePhysicalDeliveryAsync(
            string deliveryCode,
            int producerId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Marks an order and its payment record as paid once Stripe Sandbox confirms the payment intent.
        /// </summary>
        /// <param name="orderId">Identifier of the order to confirm.</param>
        /// <param name="buyerId">Authenticated buyer identifier.</param>
        /// <param name="paymentIntentId">Confirmed Stripe payment intent identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task ConfirmOrderPaymentAsync(
            int orderId,
            int buyerId,
            string paymentIntentId,
            CancellationToken cancellationToken = default); 
        /// <summary>Releases a cancelled intent's reservation once, scoped to its buyer.</summary>
        Task ReleaseCancelledIntentAsync(int orderId, int buyerId, CancellationToken cancellationToken);
    }
}