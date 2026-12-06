using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Exposes REST endpoints to publish, browse, update, evaluate closing rules, and cancel
    /// crowd-buying batches and their closed packages.
    /// </summary>
    [ApiController]
    [Route("api/v1/batches")]
    [Produces("application/json")]
    public class BatchController : ControllerBase
    {
        private readonly IBatchService _batchService;
        private readonly ILogger<BatchController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="BatchController"/> class.
        /// </summary>
        /// <param name="batchService">Domain service handling batch lifecycle and stock rules.</param>
        /// <param name="logger">Structured logger for batch operations.</param>
        public BatchController(IBatchService batchService, ILogger<BatchController> logger)
        {
            _batchService = batchService;
            _logger = logger;
        }

        /// <summary>
        /// Publishes a new active crowd-buying batch with its closed packages for the authenticated producer.
        /// </summary>
        /// <remarks>
        /// Validates that the base product belongs to the producer and is active, the delivery point
        /// is active, the closing date precedes the delivery date, and at least one valid package is defined.
        ///
        /// Ejemplo de respuesta exitosa (201 Created):
        ///
        ///     {
        ///         "batchId": 42,
        ///         "mensaje": "El lote se publicó correctamente."
        ///     }
        /// </remarks>
        /// <param name="request">Batch metadata, schedule, stock thresholds, and closed package definitions.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Confirmation message and identifier of the newly published batch.</returns>
        [HttpPost]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CreateBatchAsync(
            [FromBody] CreateBatchRequestDto request,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("El productor {ProducerId} solicitó publicar un nuevo lote.", producerId);
            }

            int batchId = await _batchService.CreateBatchAsync(producerId, request, cancellationToken);

            return CreatedAtAction(
                nameof(GetBatchByIdAsync),
                new { batchId },
                new
                {
                    batchId,
                    mensaje = "El lote se publicó correctamente."
                });
        }

        /// <summary>
        /// Retrieves active, non-expired batches with optional search, category, delivery point, and pagination filters.
        /// </summary>
        /// <remarks>
        /// Publicly accessible endpoint used by the storefront catalog. Only batches currently open
        /// for reservations are included.
        /// </remarks>
        /// <param name="filter">Query parameters for search text, category, delivery point, and pagination.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Paginated collection of active batch summaries.</returns>
        [HttpGet]
        [AllowAnonymous]
        [ProducesResponseType(typeof(BatchPageResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetActiveBatchesAsync(
            [FromQuery] BatchQueryFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            BatchPageResponseDto result = await _batchService.GetActiveBatchesAsync(filter, cancellationToken);
            return Ok(result);
        }

        /// <summary>
        /// Retrieves a paginated list of all batches created by the authenticated producer across statuses.
        /// </summary>
        /// <param name="page">One-based page number to retrieve (defaults to 1).</param>
        /// <param name="pageSize">Maximum number of batches per page (defaults to 10).</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Paginated collection of batches owned by the authenticated producer.</returns>
        [HttpGet("producer")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(typeof(BatchPageResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<IActionResult> GetBatchesByProducerAsync(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó consultar sus lotes (página {Page}, tamaño {PageSize}).",
                    producerId,
                    page,
                    pageSize);
            }

            BatchPageResponseDto result = await _batchService.GetBatchesByProducerAsync(
                producerId,
                page,
                pageSize,
                cancellationToken);

            return Ok(result);
        }

        /// <summary>
        /// Retrieves complete details, delivery point info, and available closed packages for a specific batch.
        /// </summary>
        /// <param name="batchId">Unique identifier of the batch to inspect.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Full batch details including its configured packages.</returns>
        [HttpGet("{batchId:int}")]
        [AllowAnonymous]
        [ActionName(nameof(GetBatchByIdAsync))]
        [ProducesResponseType(typeof(BatchDetailResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetBatchByIdAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            BatchDetailResponseDto batch = await _batchService.GetBatchByIdAsync(batchId, cancellationToken);
            return Ok(batch);
        }

        /// <summary>
        /// Updates an active batch and synchronizes its closed packages for the authenticated owner producer.
        /// </summary>
        /// <remarks>
        /// Rejects modifications when the batch is no longer active, does not belong to the caller,
        /// or attempts to reduce stock below already reserved quantities.
        /// </remarks>
        /// <param name="batchId">Unique identifier of the batch to update.</param>
        /// <param name="request">Updated batch metadata, dates, stock configuration, and package list.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Updated batch details reflecting the persisted changes.</returns>
        [HttpPut("{batchId:int}")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(typeof(BatchDetailResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdateBatchAsync(
            int batchId,
            [FromBody] SaveBatchRequestDto request,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó actualizar el lote {BatchId}.",
                    producerId,
                    batchId);
            }

            BatchDetailResponseDto updatedBatch = await _batchService.UpdateBatchAsync(
                batchId,
                producerId,
                request,
                cancellationToken);

            return Ok(updatedBatch);
        }

        /// <summary>
        /// Evaluates closing conditions for an active batch based on its closing date and minimum goal.
        /// </summary>
        /// <remarks>
        /// Transitions the batch to its closed or failed state when closing conditions are met and triggers
        /// asynchronous status notifications. Leaves the batch open if it is still within its active window.
        ///
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "El lote fue cerrado con estado Confirmed.",
        ///         "resultado": {
        ///             "batchId": 42,
        ///             "statusChanged": true,
        ///             "newStatus": "Confirmed"
        ///         }
        ///     }
        /// </remarks>
        /// <param name="batchId">Unique identifier of the batch to evaluate.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Status message and evaluation details indicating whether the batch state changed.</returns>
        [HttpPatch("{batchId:int}/close")]
        [Authorize(Roles = "Producer,Admin,MasterAdmin")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CloseBatchAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            int userId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El usuario {UserId} solicitó evaluar el cierre del lote {BatchId}.",
                    userId,
                    batchId);
            }

            BatchClosingResponseDto result = await _batchService.EvaluateBatchClosingAsync(batchId, cancellationToken);

            string responseMessage = result.StatusChanged
                ? $"El lote fue cerrado con estado {result.NewStatus}."
                : "El lote sigue vigente y aún no cumple las condiciones de cierre.";

            return Ok(new
            {
                mensaje = responseMessage,
                resultado = result
            });
        }

        /// <summary>
        /// Cancels an active batch belonging to the authenticated producer.
        /// </summary>
        /// <remarks>
        /// Prevents cancellation if the batch is already closed, cancelled, or violates active order constraints.
        ///
        /// Ejemplo de respuesta exitosa (200 OK):
        ///
        ///     {
        ///         "mensaje": "El lote ha sido cancelado correctamente."
        ///     }
        /// </remarks>
        /// <param name="batchId">Unique identifier of the batch to cancel.</param>
        /// <param name="cancellationToken">Token used to cancel the asynchronous request.</param>
        /// <returns>Confirmation message indicating that the batch was cancelled.</returns>
        [HttpPatch("{batchId:int}/cancel")]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> CancelBatchAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            int producerId = User.GetUserId();

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "El productor {ProducerId} solicitó cancelar el lote {BatchId}.",
                    producerId,
                    batchId);
            }

            await _batchService.CancelBatchAsync(batchId, producerId, cancellationToken);

            return Ok(new
            {
                mensaje = "El lote ha sido cancelado correctamente."
            });
        }
    }
}