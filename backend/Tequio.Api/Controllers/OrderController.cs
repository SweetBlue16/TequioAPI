using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Exposes REST endpoints for atomic checkout with Stripe Sandbox, payment confirmation,
    /// buyer order history, and physical delivery code validation.
    /// </summary>
    [ApiController]
    [Route("api/v1/orders")]
    [Produces("application/json")]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly ILogger<OrderController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrderController"/> class.
        /// </summary>
        /// <param name="orderService">Domain service orchestrating atomic stock reservation, payments, and delivery.</param>
        /// <param name="logger">Structured logger for order and payment events.</param>
        public OrderController(IOrderService orderService, ILogger<OrderController> logger)
        {
            _orderService = orderService;
            _logger = logger;
        }

        /// <summary>
        /// Reserves batch stock atomically and creates a Stripe Sandbox PaymentIntent for the authenticated buyer.
        /// </summary>
        /// <remarks>
        /// Stock is deducted atomically in SQL Server before requesting the Stripe PaymentIntent.
        /// If Stripe fails to initialize the payment (<c>402 Payment Required</c>), reserved stock is automatically reverted.
        /// Returns <c>409 Conflict</c> when requested quantities exceed available batch stock or the batch is closed.
        /// </remarks>
        /// <param name="request">Target batch identifier, selected package quantities, and idempotency key.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Created order summary, unique delivery code, and Stripe client secret for checkout completion.</returns>
        [HttpPost]
        [Authorize(Roles = "Buyer, Producer")]
        [ProducesResponseType(typeof(CreateOrderResponseDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status402PaymentRequired)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateOrderAsync(
            [FromBody] CreateOrderRequestDto request,
            CancellationToken cancellationToken = default)
        {
            int buyerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El comprador {BuyerId} inició el checkout para el lote {BatchId}.",
                    buyerId,
                    request.BatchId);
            }

            CreateOrderResponseDto response = await _orderService.CreateOrderAsync(
                buyerId,
                request,
                cancellationToken);

            return Created($"/api/v1/orders/{response.OrderId}", response);
        }

        /// <summary>
        /// Verifies a Stripe Sandbox PaymentIntent status and marks the authenticated buyer's order as paid.
        /// </summary>
        /// <remarks>
        /// Verifies that the order belongs to the caller and that the Stripe PaymentIntent succeeded
        /// before updating the order status and emailing the digital receipt.
        /// </remarks>
        /// <param name="orderId">Unique identifier of the order to confirm.</param>
        /// <param name="request">Payload containing the Stripe PaymentIntent identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>No content response once the payment has been verified and recorded.</returns>
        [HttpPatch("{orderId:int}/confirm-payment")]
        [ProducesResponseType(StatusCodes.Status410Gone)]
        [Authorize(Roles = "Buyer, Producer")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status402PaymentRequired)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ConfirmOrderPaymentAsync(
            int orderId,
            [FromBody] ConfirmOrderPaymentRequestDto request,
            CancellationToken cancellationToken = default)
        {
            int buyerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El comprador {BuyerId} solicitó confirmar el pago de la orden {OrderId}.",
                    buyerId,
                    orderId);
            }

            await _orderService.ConfirmOrderPaymentAsync(
                buyerId,
                orderId,
                request.PaymentIntentId,
                cancellationToken);

            return NoContent();
        }

        /// <summary>
        /// Retrieves the complete order history, delivery codes, and package details of the authenticated buyer.
        /// </summary>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>List of historical and active orders belonging to the authenticated buyer.</returns>
        [HttpGet("me")]
        [Authorize(Roles = "Buyer, Producer")]
        [ProducesResponseType(typeof(List<BuyerOrderHistoryDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetMyOrdersAsync(CancellationToken cancellationToken = default)
        {
            int buyerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El comprador {BuyerId} solicitó consultar su historial de órdenes.",
                    buyerId);
            }

            List<BuyerOrderHistoryDto> orders = await _orderService.GetBuyerOrdersAsync(buyerId, cancellationToken);
            return Ok(orders);
        }

        /// <summary>
        /// Validates and permanently redeems a buyer's delivery code during physical handoff.
        /// </summary>
        /// <remarks>
        /// Only the producer who owns the associated batch can redeem the code. Returns <c>409 Conflict</c>
        /// if the order was already delivered, cancelled, or is not paid.
        /// </remarks>
        /// <param name="request">Payload containing the alphanumeric delivery code presented by the buyer.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Physical delivery confirmation details including buyer and package summary.</returns>
        [HttpPost("validate-delivery")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(typeof(ValidateDeliveryResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ValidateDeliveryAsync(
            [FromBody] ValidateDeliveryRequestDto request,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó validar un código de entrega física.",
                    producerId);
            }

            ValidateDeliveryResponseDto result = await _orderService.ValidatePhysicalDeliveryAsync(
                producerId,
                request,
                cancellationToken);

            return Ok(result);
        }

        /// <summary>
        /// Previews buyer and package details for a delivery code without consuming it.
        /// </summary>
        /// <remarks>
        /// Verifies that the delivery code exists, is unused, paid, and belongs to a batch owned by the caller.
        /// </remarks>
        /// <param name="request">Payload containing the delivery code and optional batch identifier.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Buyer and package breakdown for handover verification.</returns>
        [HttpPost("preview-delivery")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(typeof(PreviewDeliveryResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> PreviewDeliveryAsync(
            [FromBody] PreviewDeliveryRequestDto request,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó previsualizar un código de entrega física.",
                    producerId);
            }

            PreviewDeliveryResponseDto result = await _orderService.PreviewPhysicalDeliveryAsync(
                producerId,
                request,
                cancellationToken);

            return Ok(result);
        }

        /// <summary>
        /// Retrieves confirmed physical deliveries and completion counters for a batch owned by the caller.
        /// </summary>
        /// <param name="batchId">Unique identifier of the batch to inspect.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Order completion counters and list of confirmed physical deliveries.</returns>
        [HttpGet("batch/{batchId:int}/deliveries")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(typeof(BatchDeliveriesResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetBatchDeliveriesAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó consultar las entregas confirmadas del lote {BatchId}.",
                    producerId,
                    batchId);
            }

            BatchDeliveriesResponseDto result = await _orderService.GetBatchConfirmedDeliveriesAsync(
                batchId,
                producerId,
                cancellationToken);

            return Ok(result);
        }
    }
}