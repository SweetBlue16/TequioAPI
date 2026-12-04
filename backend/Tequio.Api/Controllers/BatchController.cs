using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Tequio.Api.Extensions;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;

namespace Tequio.Api.Controllers
{
    /// <summary>
    /// Controller exposing REST endpoints for active batches.
    /// </summary>
    [ApiController]
    [Route("api/v1/batches")]
    public class BatchController : ControllerBase
    {
        private readonly IBatchService _batchService;
        private readonly ILogger<BatchController> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="BatchController"/> class.
        /// </summary>
        /// <param name="batchService">Batch business service.</param>
        /// <param name="logger">Controller logger.</param>
        public BatchController(IBatchService batchService, ILogger<BatchController> logger)
        {
            _batchService = batchService;
            _logger = logger;
        }

        /// <summary>
        /// Publishes a new active batch with its closed packages for the authenticated producer.
        /// </summary>
        /// <param name="request">Batch creation payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>201 Created response containing the created batch identifier and confirmation message.</returns>
        [HttpPost]
        [Authorize(Roles = "Producer")]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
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
        /// Retrieves active and non-expired batches with optional filtering and pagination.
        /// </summary>
        /// <param name="filter">Query parameters for search, category, delivery point, and paging.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response containing the paginated list of active batches.</returns>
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
        /// Retrieves a paginated list of batches created by the authenticated producer.
        /// </summary>
        /// <param name="page">1-based page number.</param>
        /// <param name="pageSize">Maximum number of items per page.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response containing the paginated list of producer batches.</returns>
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
        /// Retrieves the complete detail and closed packages of a specific active batch.
        /// </summary>
        /// <param name="batchId">Batch identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response with the batch detail, or 404 Not Found if unavailable.</returns>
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
        /// Updates an active batch and synchronizes its closed packages for the authenticated producer.
        /// </summary>
        /// <param name="batchId">Batch identifier to update.</param>
        /// <param name="request">Updated batch and package payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response containing the updated batch detail.</returns>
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
        /// Evaluates automatic closing rules for an active batch.
        /// </summary>
        /// <param name="batchId">Batch identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response with the closing evaluation result and confirmation message.</returns>
        [HttpPatch("{batchId:int}/close")]
        [Authorize(Roles = "Producer,Admin,MasterAdmin")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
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
        /// <param name="batchId">Batch identifier to cancel.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>200 OK response with confirmation message.</returns>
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