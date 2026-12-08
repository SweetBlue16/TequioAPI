using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net.Sockets;
using System.Security.Authentication;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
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

        /// <summary>
        /// Verifies the Stripe Sandbox payment intent status and marks the order as paid.
        /// </summary>
        /// <param name="buyerId">Authenticated buyer identifier.</param>
        /// <param name="orderId">Order identifier to confirm.</param>
        /// <param name="paymentIntentId">Stripe payment intent identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task ConfirmOrderPaymentAsync(
            int buyerId,
            int orderId,
            string paymentIntentId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Previews a physical delivery code for a batch belonging to the authenticated producer without burning it.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="request">Delivery preview request payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Buyer and package breakdown for physical handover verification.</returns>
        Task<PreviewDeliveryResponseDto> PreviewPhysicalDeliveryAsync(
            int producerId,
            PreviewDeliveryRequestDto request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves confirmed physical deliveries and completion counters for a batch owned by the producer.
        /// </summary>
        /// <param name="batchId">Batch identifier.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Summary counters and list of confirmed physical deliveries.</returns>
        Task<BatchDeliveriesResponseDto> GetBatchConfirmedDeliveriesAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Orchestrates atomic checkout with Stripe Sandbox compensation and physical delivery validation.
    /// </summary>
    public sealed class OrderService : IOrderService
    {
        private const string DefaultCurrency = "mxn";

        private readonly IOrderRepository _orderRepository;
        private readonly IDeliveryReadRepository _deliveryReadRepository;
        private readonly IStripePaymentService _stripePaymentService;
        private readonly IEmailService _emailService;
        private readonly IUserRepository _userRepository;
        private readonly IBatchRepository _batchRepository;
        private readonly ILogger<OrderService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrderService"/> class.
        /// </summary>
        /// <param name="orderRepository">Order stored-procedure repository.</param>
        /// <param name="deliveryReadRepository">Read-only delivery preview and batch delivery history repository.</param>
        /// <param name="stripePaymentService">Stripe Sandbox payment gateway service.</param>
        /// <param name="emailService">Asynchronous SMTP email delivery service.</param>
        /// <param name="userRepository">User profile repository for buyer contact details.</param>
        /// <param name="batchRepository">Batch repository for package and delivery point details.</param>
        /// <param name="logger">Service logger.</param>
        public OrderService(
            IOrderRepository orderRepository,
            IDeliveryReadRepository deliveryReadRepository,
            IStripePaymentService stripePaymentService,
            IEmailService emailService,
            IUserRepository userRepository,
            IBatchRepository batchRepository,
            ILogger<OrderService> logger)
        {
            _orderRepository = orderRepository;
            _deliveryReadRepository = deliveryReadRepository;
            _stripePaymentService = stripePaymentService;
            _emailService = emailService;
            _userRepository = userRepository;
            _batchRepository = batchRepository;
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
                throw new ArgumentException(ErrorMessages.OrderBuyerIdRequired);
            }

            if (request is null || request.BatchId <= 0 || request.Packages is null || request.Packages.Count == 0)
            {
                throw new ArgumentException(ErrorMessages.OrderBatchAndPackagesRequired);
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

                throw new OrderPaymentFailedException(ErrorMessages.OrderPaymentFailed, exception);
            }

            if (paymentIntent is null
                || string.IsNullOrWhiteSpace(paymentIntent.ClientSecret)
                || IsFailedPaymentStatus(paymentIntent.Status))
            {
                string reason = ErrorMessages.OrderPaymentRejectedByGateway;

                _logger.LogWarning(
                    "Stripe rechazó o canceló el intento de pago para la orden {OrderId} (estado: {Status}).",
                    atomicOrder.OrderId,
                    paymentIntent?.Status ?? "Desconocido");

                await _orderRepository.RevertOrderStockAsync(
                    atomicOrder.OrderId,
                    reason,
                    cancellationToken);

                throw new OrderPaymentFailedException(ErrorMessages.OrderPaymentRejected);
            }

            await TrySendOrderReceiptEmailAsync(buyerId, request, atomicOrder, cancellationToken);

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
                throw new ArgumentException(ErrorMessages.OrderHistoryBuyerIdRequired);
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
                throw new ArgumentException(ErrorMessages.DeliveryProducerIdRequired);
            }

            if (request is null || string.IsNullOrWhiteSpace(request.DeliveryCode))
            {
                throw new ArgumentException(ErrorMessages.InvalidDeliveryCode);
            }

            return await _orderRepository.ValidatePhysicalDeliveryAsync(
                request.DeliveryCode,
                producerId,
                cancellationToken);
        }

        /// <inheritdoc />
        public async Task ConfirmOrderPaymentAsync(
            int buyerId,
            int orderId,
            string paymentIntentId,
            CancellationToken cancellationToken = default)
        {
            if (buyerId <= 0)
            {
                throw new ArgumentException(ErrorMessages.OrderBuyerIdRequired);
            }

            if (orderId <= 0 || string.IsNullOrWhiteSpace(paymentIntentId))
            {
                throw new ArgumentException(ErrorMessages.PaymentIntentIdRequired);
            }

            PaymentConfirmationResultDto confirmation = await _stripePaymentService.ConfirmPaymentStatusAsync(
                paymentIntentId.Trim(),
                cancellationToken);

            bool matchesReservation = confirmation.PaymentIntentId == paymentIntentId.Trim()
                && confirmation.OrderId == orderId.ToString(CultureInfo.InvariantCulture)
                && confirmation.BuyerId == buyerId.ToString(CultureInfo.InvariantCulture);
            if (!confirmation.IsSucceeded)
            {
                if (matchesReservation && (confirmation.Status == "canceled" ||
                    (confirmation.HasCardDecline && await _stripePaymentService.CancelDeclinedIntentAsync(
                        confirmation.PaymentIntentId, cancellationToken))))
                {
                    await _orderRepository.ReleaseCancelledIntentAsync(orderId, buyerId, cancellationToken);
                    throw new ReservationReleasedException();
                }
                throw new OrderPaymentFailedException(
                    confirmation.FailureMessage ?? ErrorMessages.OrderPaymentRejected);
            }

            // A successful intent must belong to this reservation even before SQL
            // has persisted the first payment reference.
            if (!matchesReservation)
            {
                throw new OrderPaymentFailedException(ErrorMessages.OrderPaymentRejected);
            }

            await _orderRepository.ConfirmOrderPaymentAsync(
                orderId,
                buyerId,
                confirmation.PaymentIntentId,
                cancellationToken);
        }

        /// <inheritdoc />
        public async Task<PreviewDeliveryResponseDto> PreviewPhysicalDeliveryAsync(
            int producerId,
            PreviewDeliveryRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (producerId <= 0)
            {
                throw new ArgumentException(ErrorMessages.DeliveryProducerIdRequired);
            }

            if (request is null || string.IsNullOrWhiteSpace(request.DeliveryCode))
            {
                throw new ArgumentException(ErrorMessages.InvalidDeliveryCode);
            }

            return await _deliveryReadRepository.PreviewPhysicalDeliveryAsync(
                request.DeliveryCode,
                producerId,
                request.BatchId,
                cancellationToken);
        }

        /// <inheritdoc />
        public async Task<BatchDeliveriesResponseDto> GetBatchConfirmedDeliveriesAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default)
        {
            if (producerId <= 0)
            {
                throw new ArgumentException(ErrorMessages.DeliveryProducerIdRequired);
            }

            if (batchId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchId);
            }

            return await _deliveryReadRepository.GetBatchConfirmedDeliveriesAsync(
                batchId,
                producerId,
                cancellationToken);
        }

        /// <summary>
        /// Attempts to send the HTML receipt email without ever reverting a confirmed order on SMTP failures.
        /// </summary>
        private async Task TrySendOrderReceiptEmailAsync(
            int buyerId,
            CreateOrderRequestDto request,
            AtomicOrderResultDto atomicOrder,
            CancellationToken cancellationToken)
        {
            string orderFolio = FormatOrderFolio(atomicOrder.OrderId);

            try
            {
                OrderReceiptEmailDto? receiptData = await BuildOrderReceiptEmailDtoAsync(
                    buyerId,
                    request,
                    atomicOrder,
                    orderFolio,
                    cancellationToken);

                if (receiptData is null)
                {
                    _logger.LogWarning(
                        "No se envió el comprobante de la orden {OrderFolio} porque faltan datos del comprador.",
                        orderFolio);
                    return;
                }

                await _emailService.SendOrderReceiptEmailAsync(receiptData, cancellationToken);
            }
            catch (EmailDeliveryException exception)
            {
                _logger.LogError(
                    exception,
                    "No se pudo enviar el comprobante por correo para la orden {OrderFolio} tras confirmar el pago.",
                    orderFolio);
            }
            catch (AuthenticationException exception)
            {
                _logger.LogError(
                    exception,
                    "Error de autenticación SMTP al enviar el comprobante de la orden {OrderFolio}.",
                    orderFolio);
            }
            catch (SocketException exception)
            {
                _logger.LogError(
                    exception,
                    "Error de conexión SMTP al enviar el comprobante de la orden {OrderFolio}.",
                    orderFolio);
            }
            catch (IOException exception)
            {
                _logger.LogError(
                    exception,
                    "Error de red al enviar el comprobante de la orden {OrderFolio}.",
                    orderFolio);
            }
            catch (KeyNotFoundException exception)
            {
                _logger.LogWarning(
                    exception,
                    "No se encontraron datos complementarios para enviar el comprobante de la orden {OrderFolio}.",
                    orderFolio);
            }
            catch (ArgumentException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Los datos del comprobante de la orden {OrderFolio} no son válidos para envío por correo.",
                    orderFolio);
            }
        }

        /// <summary>
        /// Composes the receipt DTO using buyer profile and batch delivery point details.
        /// </summary>
        private async Task<OrderReceiptEmailDto?> BuildOrderReceiptEmailDtoAsync(
            int buyerId,
            CreateOrderRequestDto request,
            AtomicOrderResultDto atomicOrder,
            string orderFolio,
            CancellationToken cancellationToken)
        {
            UserProfileDto? buyerProfile = await _userRepository.GetUserProfileAsync(buyerId);

            if (buyerProfile is null || string.IsNullOrWhiteSpace(buyerProfile.Email))
            {
                return null;
            }

            BatchDetailResponseDto? batchDetail = await _batchRepository.GetBatchByIdAsync(
                request.BatchId,
                cancellationToken);

            List<OrderReceiptPackageItemDto> packages = BuildReceiptPackages(request.Packages, batchDetail);

            return new OrderReceiptEmailDto
            {
                BuyerEmail = buyerProfile.Email.Trim(),
                BuyerName = BuildFullBuyerName(buyerProfile),
                OrderFolio = orderFolio,
                ProducerName = batchDetail?.ProducerName ?? string.Empty,
                PurchaseDate = DateTime.UtcNow,
                Packages = packages,
                TotalAmount = atomicOrder.TotalPaid,
                DeliveryPointName = batchDetail?.DeliveryPointName ?? string.Empty,
                DeliveryPointAddress = FormatDeliveryPointAddress(batchDetail),
                DeliveryPointBusinessHours = batchDetail?.DeliveryPointBusinessHours ?? string.Empty,
                DeliveryCode = atomicOrder.DeliveryCode
            };
        }

        private static List<OrderReceiptPackageItemDto> BuildReceiptPackages(
            List<OrderPackageItemDto> requestedPackages,
            BatchDetailResponseDto? batchDetail)
        {
            Dictionary<int, BatchPackageResponseDto> packagesById = batchDetail?.Packages
                .ToDictionary(package => package.PackageId)
                ?? new Dictionary<int, BatchPackageResponseDto>();

            var items = new List<OrderReceiptPackageItemDto>();

            foreach (OrderPackageItemDto requested in requestedPackages)
            {
                if (packagesById.TryGetValue(requested.PackageId, out BatchPackageResponseDto? matchedPackage))
                {
                    items.Add(new OrderReceiptPackageItemDto
                    {
                        PackageName = matchedPackage.PackageName,
                        Quantity = requested.Quantity,
                        Subtotal = matchedPackage.Price * requested.Quantity
                    });
                }
                else
                {
                    items.Add(new OrderReceiptPackageItemDto
                    {
                        PackageName = $"Paquete #{requested.PackageId}",
                        Quantity = requested.Quantity,
                        Subtotal = 0m
                    });
                }
            }

            return items;
        }

        private static string BuildFullBuyerName(UserProfileDto buyerProfile)
        {
            string[] parts = new[]
            {
                buyerProfile.FirstName,
                buyerProfile.PaternalLastName,
                buyerProfile.MaternalLastName ?? string.Empty
            };

            return string.Join(
                " ",
                parts.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));
        }

        private static string FormatDeliveryPointAddress(BatchDetailResponseDto? batchDetail)
        {
            if (batchDetail is null)
            {
                return string.Empty;
            }

            string streetAndNumber = $"{batchDetail.DeliveryPointStreet} {batchDetail.DeliveryPointNumber}".Trim();
            string[] parts = new[]
            {
                streetAndNumber,
                batchDetail.DeliveryPointNeighborhood,
                batchDetail.DeliveryPointCity,
                batchDetail.DeliveryPointZipCode
            };

            return string.Join(
                ", ",
                parts.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part.Trim()));
        }

        private static string FormatOrderFolio(int orderId)
        {
            return $"TQ-{orderId.ToString("D6", CultureInfo.InvariantCulture)}";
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
