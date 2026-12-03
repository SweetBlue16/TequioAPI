using Microsoft.Extensions.Logging;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Defines business operations for publishing, querying, and closing active batches.
    /// </summary>
    public interface IBatchService
    {
        /// <summary>
        /// Validates business rules and publishes a new active batch for the producer.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="request">Batch creation data.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The created batch identifier.</returns>
        Task<int> CreateBatchAsync(
            int producerId,
            CreateBatchRequestDto request,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves a paginated list of active batches applying optional filters.
        /// </summary>
        /// <param name="filter">Search, category, delivery point, and pagination parameters.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paginated list of active batches.</returns>
        Task<BatchPageResponseDto> GetActiveBatchesAsync(
            BatchQueryFilterDto filter,
            CancellationToken cancellationToken = default);
        
        /// <summary>
        /// Retrieves a paginated list of batches created by the specified producer.
        /// </summary>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="page">1-based page number.</param>
        /// <param name="pageSize">Maximum number of batches per page.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Paginated list of batches belonging to the producer.</returns>
        Task<BatchPageResponseDto> GetBatchesByProducerAsync(
            int producerId,
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Retrieves the complete detail of an active batch or throws if unavailable.
        /// </summary>
        /// <param name="batchId">Batch identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Detailed batch DTO including closed packages.</returns>
        Task<BatchDetailResponseDto> GetBatchByIdAsync(
            int batchId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Evaluates automatic closing rules for the specified batch.
        /// </summary>
        /// <param name="batchId">Batch identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Closing evaluation outcome.</returns>
        Task<BatchClosingResponseDto> EvaluateBatchClosingAsync(
            int batchId,
            CancellationToken cancellationToken = default);
        
        /// <summary>
        /// Cancels an active batch owned by the specified producer.
        /// </summary>
        /// <param name="batchId">Batch identifier to cancel.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task CancelBatchAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Implements business validation and orchestration for active batches.
    /// </summary>
    public sealed class BatchService : IBatchService
    {
        private readonly IBatchRepository _batchRepository;
        private readonly ILogger<BatchService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="BatchService"/> class.
        /// </summary>
        /// <param name="batchRepository">Batch data access repository.</param>
        /// <param name="logger">Service logger.</param>
        public BatchService(IBatchRepository batchRepository, ILogger<BatchService> logger)
        {
            _batchRepository = batchRepository;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<int> CreateBatchAsync(
            int producerId,
            CreateBatchRequestDto request,
            CancellationToken cancellationToken = default)
        {
            ValidateCreateBatchRequest(producerId, request);

            int batchId = await _batchRepository.CreateBatchAsync(producerId, request, cancellationToken);

            _logger.LogInformation(
                "El productor {ProducerId} publicó exitosamente el lote {BatchId}.",
                producerId,
                batchId);

            return batchId;
        }

        /// <inheritdoc />
        public async Task<BatchPageResponseDto> GetActiveBatchesAsync(
            BatchQueryFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(filter);

            if (filter.Page < 1)
            {
                throw new ArgumentException(ErrorMessages.NegativePageNumber);
            }

            if (filter.PageSize is < 1 or > 100)
            {
                throw new ArgumentException(ErrorMessages.InvalidPageSizeRange);
            }

            List<BatchSummaryResponseDto> activeBatches = await _batchRepository.GetActiveBatchesAsync(
                filter,
                cancellationToken);

            int skipCount = (filter.Page - 1) * filter.PageSize;
            List<BatchSummaryResponseDto> pagedItems = activeBatches
                .Skip(skipCount)
                .Take(filter.PageSize)
                .ToList();

            return new BatchPageResponseDto
            {
                Page = filter.Page,
                PageSize = filter.PageSize,
                TotalCount = activeBatches.Count,
                Items = pagedItems
            };
        }
        
        /// <inheritdoc />
        public async Task<BatchPageResponseDto> GetBatchesByProducerAsync(
            int producerId,
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            if (producerId <= 0)
            {
                throw new UnauthorizedAccessException(ErrorMessages.BatchProducerUnauthorized);
            }

            if (page < 1)
            {
                throw new ArgumentException(ErrorMessages.NegativePageNumber);
            }

            if (pageSize is < 1 or > 100)
            {
                throw new ArgumentException(ErrorMessages.InvalidPageSizeRange);
            }

            int pageIndex = page - 1;
            var (batches, totalCount) = await _batchRepository.GetBatchesByProducerAsync(
                producerId,
                pageIndex,
                pageSize,
                cancellationToken);

            _logger.LogInformation(
                "El productor {ProducerId} consultó sus lotes (página {Page}, tamaño {PageSize}, total {TotalCount}).",
                producerId,
                page,
                pageSize,
                totalCount);

            return new BatchPageResponseDto
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                Items = batches
            };
        }

        /// <inheritdoc />
        public async Task<BatchDetailResponseDto> GetBatchByIdAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            if (batchId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchId);
            }

            BatchDetailResponseDto? batch = await _batchRepository.GetBatchByIdAsync(batchId, cancellationToken);

            if (batch is null)
            {
                _logger.LogWarning("No se encontró el lote vigente con identificador {BatchId}.", batchId);
                throw new KeyNotFoundException(ErrorMessages.BatchNotFoundOrUnavailable);
            }

            return batch;
        }

        /// <inheritdoc />
        public async Task<BatchClosingResponseDto> EvaluateBatchClosingAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            if (batchId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchId);
            }

            BatchClosingResponseDto? closingResult = await _batchRepository.EvaluateBatchClosingAsync(
                batchId,
                cancellationToken);

            if (closingResult is null)
            {
                _logger.LogInformation(
                    "Se evaluó el lote {BatchId} y permanece sin cambios de estado.",
                    batchId);

                return new BatchClosingResponseDto
                {
                    BatchId = batchId,
                    PreviousStatus = "Active",
                    NewStatus = "Active",
                    EvaluatedAtUtc = DateTime.UtcNow,
                    StatusChanged = false
                };
            }

            _logger.LogInformation(
                "El lote {BatchId} cambió de estado de {PreviousStatus} a {NewStatus}.",
                closingResult.BatchId,
                closingResult.PreviousStatus,
                closingResult.NewStatus);

            return closingResult;
        }
        
        /// <inheritdoc />
        public async Task CancelBatchAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default)
        {
            if (producerId <= 0)
            {
                throw new UnauthorizedAccessException(ErrorMessages.BatchProducerUnauthorized);
            }

            if (batchId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchId);
            }

            await _batchRepository.CancelBatchAsync(batchId, producerId, cancellationToken);

            _logger.LogInformation(
                "El productor {ProducerId} canceló exitosamente el lote {BatchId}.",
                producerId,
                batchId);
        }

        /// <summary>
        /// Enforces prerequisites, deadline, and package uniqueness before persisting a batch.
        /// </summary>
        private void ValidateCreateBatchRequest(int producerId, CreateBatchRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (producerId <= 0)
            {
                throw new UnauthorizedAccessException(ErrorMessages.BatchProducerUnauthorized);
            }

            if (request.BaseProductId <= 0)
            {
                throw new ArgumentException(ErrorMessages.MustSelectValidBaseProduct);
            }

            if (request.DeliveryPointId <= 0)
            {
                throw new ArgumentException(ErrorMessages.DeliveryPointInactiveOrNotFound);
            }

            if (string.IsNullOrWhiteSpace(request.BatchName) || string.IsNullOrWhiteSpace(request.Description))
            {
                throw new ArgumentException(ErrorMessages.RequiredFieldMissing);
            }

            if (request.MinimumGoal < 1)
            {
                throw new ArgumentException(ErrorMessages.InvalidMinimumGoal);
            }

            if (request.Deadline <= DateTime.UtcNow)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchDeadline);
            }

            if (request.Packages.Count == 0)
            {
                _logger.LogWarning(
                    "El productor {ProducerId} intentó publicar un lote sin paquetes cerrados.",
                    producerId);
                throw new ArgumentException(ErrorMessages.AtLeastOneClosedPackage);
            }

            var seenPackageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalInventory = 0;

            foreach (CreateBatchPackageDto package in request.Packages)
            {
                if (string.IsNullOrWhiteSpace(package.PackageName)
                    || string.IsNullOrWhiteSpace(package.Content)
                    || package.Price <= 0
                    || package.AvailableQuantity <= 0)
                {
                    throw new ArgumentException(ErrorMessages.PackageRequirementsNotMet);
                }

                string normalizedName = package.PackageName.Trim();

                if (!seenPackageNames.Add(normalizedName))
                {
                    throw new ArgumentException(ErrorMessages.DuplicatePackageNames);
                }

                totalInventory += package.AvailableQuantity;
            }

            if (totalInventory < request.MinimumGoal)
            {
                throw new ArgumentException(ErrorMessages.BatchInventoryInsufficientForGoal);
            }
        }
    }
}