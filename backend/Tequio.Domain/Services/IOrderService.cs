using Microsoft.Extensions.Logging;
using System.Globalization;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Business service contract for checkout orchestration, buyer order history, and delivery validation.
    /// </summary>
    public interface IOrderService
    {
        /// <summary>
        /// Executes atomic stock reservation, creates a Stripe Sandbox payment intent,
        /// and reverts inventory automatically if payment processing fails.
        /// </summary>
        /// <param name="buyerId">Authenticated buyer identifier.</param>
        /// <param name="request">Order creation request payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Order confirmation details including delivery code and Stripe client secret.</returns>
        Task<CreateOrderResponseDto> CreateOrderAsync(
            int buyerId,
            CreateOrderRequestDto request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the authenticated buyer's order history and receipt information.
        /// </summary>
        /// <param name="buyerId">Authenticated buyer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>List of orders placed by the buyer.</returns>
        Task<List<BuyerOrderHistoryDto>> GetBuyerOrdersAsync(
            int buyerId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Validates a physical delivery code for a batch belonging to the authenticated producer.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="request">Delivery code validation request.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Confirmed physical delivery response.</returns>
        Task<ValidateDeliveryResponseDto> ValidatePhysicalDeliveryAsync(
            int producerId,
            ValidateDeliveryRequestDto request,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Orchestrates atomic checkout with Stripe Sandbox compensation and physical delivery validation.
    /// </summary>
    public sealed class OrderService : IOrderService
    {
        private const string DefaultCurrency = "mxn";

        private readonly IOrderRepository _orderRepository;
        private readonly IStripePaymentService _stripePaymentService;
        private readonly ILogger<OrderService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrderService"/> class.
        /// </summary>
        /// <param name="orderRepository">Order stored-procedure repository.</param>
        /// <param name="stripePaymentService">Stripe Sandbox payment gateway service.</param>
        /// <param name="logger">Service logger.</param>
        public OrderService(
            IOrderRepository orderRepository,
            IStripePaymentService stripePaymentService,
            ILogger<OrderService> logger)
        {
            _orderRepository = orderRepository;
            _stripePaymentService = stripePaymentService;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<CreateOrderResponseDto> CreateOrderAsync(
            int buyerId,
            CreateOrderRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (buyerId <= 0)
            {
                throw new ArgumentException("No se pudo identificar al comprador para registrar la orden.");
            }

            if (request is null || request.BatchId <= 0 || request.Packages is null || request.Packages.Count == 0)
            {
                throw new ArgumentException("Debes seleccionar un lote válido y al menos un paquete.");
            }

            AtomicOrderResultDto atomicOrder = await _orderRepository.CreateOrderAtomicAsync(
                buyerId,
                request,
                cancellationToken);

            var metadata = new Dictionary<string, string>
            {
                ["orderId"] = atomicOrder.OrderId.ToString(CultureInfo.InvariantCulture),
                ["batchId"] = request.BatchId.ToString(CultureInfo.InvariantCulture),
                ["buyerId"] = buyerId.ToString(CultureInfo.InvariantCulture)
            };

            PaymentIntentResultDto paymentIntent;

            try
            {
                paymentIntent = await _stripePaymentService.CreatePaymentIntentAsync(
                    atomicOrder.TotalPaid,
                    DefaultCurrency,
                    metadata,
                    cancellationToken);
            }
            catch (PaymentProcessingException exception)
            {
                _logger.LogError(
                    exception,
                    "Fallo al procesar el pago en Stripe para la orden {OrderId}. Se revertirá el inventario.",
                    atomicOrder.OrderId);

                await _orderRepository.RevertOrderStockAsync(
                    atomicOrder.OrderId,
                    exception.Message,
                    cancellationToken);

                throw new OrderPaymentFailedException(
                    "No se pudo procesar tu pago en este momento. El inventario reservado fue liberado.",
                    exception);
            }

            if (paymentIntent is null
                || string.IsNullOrWhiteSpace(paymentIntent.ClientSecret)
                || IsFailedPaymentStatus(paymentIntent.Status))
            {
                string reason = "El pago fue rechazado o cancelado por la pasarela de pagos.";

                _logger.LogWarning(
                    "Stripe rechazó o canceló el intento de pago para la orden {OrderId} (estado: {Status}).",
                    atomicOrder.OrderId,
                    paymentIntent?.Status ?? "Desconocido");

                await _orderRepository.RevertOrderStockAsync(
                    atomicOrder.OrderId,
                    reason,
                    cancellationToken);

                throw new OrderPaymentFailedException(
                    "Tu pago fue rechazado. El inventario reservado se devolvió correctamente.");
            }

            return new CreateOrderResponseDto
            {
                OrderId = atomicOrder.OrderId,
                DeliveryCode = atomicOrder.DeliveryCode,
                TotalPaid = atomicOrder.TotalPaid,
                PaymentIntentId = paymentIntent.PaymentIntentId,
                ClientSecret = paymentIntent.ClientSecret,
                PaymentStatus = paymentIntent.Status,
                Message = "Tu orden se registró correctamente. Completa el pago para confirmar tu compra."
            };
        }

        /// <inheritdoc />
        public async Task<List<BuyerOrderHistoryDto>> GetBuyerOrdersAsync(
            int buyerId,
            CancellationToken cancellationToken = default)
        {
            if (buyerId <= 0)
            {
                throw new ArgumentException("No se pudo identificar al comprador para consultar sus órdenes.");
            }

            return await _orderRepository.GetOrdersByBuyerAsync(buyerId, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<ValidateDeliveryResponseDto> ValidatePhysicalDeliveryAsync(
            int producerId,
            ValidateDeliveryRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (producerId <= 0)
            {
                throw new ArgumentException("No se pudo identificar al productor autenticado.");
            }

            if (request is null || string.IsNullOrWhiteSpace(request.DeliveryCode))
            {
                throw new ArgumentException("Ingresa un código de entrega válido.");
            }

            return await _orderRepository.ValidatePhysicalDeliveryAsync(
                request.DeliveryCode,
                producerId,
                cancellationToken);
        }

        /// <summary>
        /// Determines whether a Stripe payment intent status represents a failed or cancelled payment.
        /// </summary>
        private static bool IsFailedPaymentStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return true;
            }

            string normalized = status.Trim().ToLowerInvariant();
            return normalized is "canceled" or "cancelled" or "failed" or "rejected";
        }
    }
}