using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Controller exposing REST endpoints for checkout, buyer order history, and physical delivery validation.
    /// </summary>
    [ApiController]
    [Route("api/v1/orders")]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly ILogger<OrderController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrderController"/> class.
        /// </summary>
        /// <param name="orderService">Order business service.</param>
        /// <param name="logger">Controller logger.</param>
        public OrderController(IOrderService orderService, ILogger<OrderController> logger)
        {
            _orderService = orderService;
            _logger = logger;
        }

        /// <summary>
        /// Reserves stock atomically and creates a Stripe Sandbox payment intent for the authenticated buyer.
        /// </summary>
        /// <param name="request">Order creation payload containing batch and package quantities.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>201 Created with order details and Stripe client secret.</returns>
        [HttpPost]
        [Authorize(Roles = "Buyer, Producer")]
        [ProducesResponseType(typeof(CreateOrderResponseDto), StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status402PaymentRequired)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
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
        /// Confirms a Stripe Sandbox payment intent and marks the authenticated buyer's order as paid.
        /// </summary>
        /// <param name="orderId">Order identifier.</param>
        /// <param name="request">Payload containing the Stripe payment intent identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>204 No Content once the payment is confirmed.</returns>
        [HttpPatch("{orderId:int}/confirm-payment")]
        [Authorize(Roles = "Buyer, Producer")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status402PaymentRequired)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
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
        /// Retrieves the order history and digital receipts of the authenticated buyer.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK with the buyer's list of orders and package details.</returns>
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
        /// Validates and burns a buyer's delivery code for a batch owned by the authenticated producer.
        /// </summary>
        /// <param name="request">Payload containing the delivery code to validate.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK with physical delivery confirmation details.</returns>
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
    }
}