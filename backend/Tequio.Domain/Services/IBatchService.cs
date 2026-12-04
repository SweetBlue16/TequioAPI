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
        /// Validates business rules and updates an active batch owned by the producer.
        /// </summary>
        /// <param name="batchId">Batch identifier to update.</param>
        /// <param name="producerId">Authenticated producer identifier.</param>
        /// <param name="request">Updated batch and package data.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The updated batch detail including its packages.</returns>
        Task<BatchDetailResponseDto> UpdateBatchAsync(
            int batchId,
            int producerId,
            SaveBatchRequestDto request,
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
        public async Task<BatchDetailResponseDto> UpdateBatchAsync(
            int batchId,
            int producerId,
            SaveBatchRequestDto request,
            CancellationToken cancellationToken = default)
        {
            ValidateUpdateBatchRequest(batchId, producerId, request);

            BatchDetailResponseDto updatedBatch = await _batchRepository.UpdateBatchAsync(
                batchId,
                producerId,
                request,
                cancellationToken);

            _logger.LogInformation(
                "El productor {ProducerId} actualizó exitosamente el lote {BatchId}.",
                producerId,
                batchId);

            return updatedBatch;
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

            ValidateBatchCampaignFields(
                request.BaseProductId,
                request.DeliveryPointId,
                request.BatchName,
                request.Description,
                request.MinimumGoal,
                request.Deadline);

            if (request.Packages.Count == 0)
            {
                _logger.LogWarning(
                    "El productor {ProducerId} intentó publicar un lote sin paquetes cerrados.",
                    producerId);
                throw new ArgumentException(ErrorMessages.AtLeastOneClosedPackage);
            }

            ValidateCreatePackages(request.Packages, request.MinimumGoal);
        }
        
        private static void ValidateCreatePackages(
            IReadOnlyCollection<CreateBatchPackageDto> packages,
            int minimumGoal)
        {
            var seenPackageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalInventory = 0;

            foreach (CreateBatchPackageDto package in packages)
            {
                bool hasInvalidFields = string.IsNullOrWhiteSpace(package.PackageName)
                                        || string.IsNullOrWhiteSpace(package.Content)
                                        || package.Price <= 0
                                        || package.AvailableQuantity <= 0;

                if (hasInvalidFields)
                {
                    throw new ArgumentException(ErrorMessages.PackageRequirementsNotMet);
                }

                if (!seenPackageNames.Add(package.PackageName.Trim()))
                {
                    throw new ArgumentException(ErrorMessages.DuplicatePackageNames);
                }

                totalInventory += package.AvailableQuantity;
            }

            if (totalInventory < minimumGoal)
            {
                throw new ArgumentException(ErrorMessages.BatchInventoryInsufficientForGoal);
            }
        }
        
        /// <summary>
        /// Enforces identifiers, campaign bounds, and package integrity before updating a batch.
        /// </summary>
        private void ValidateUpdateBatchRequest(int batchId, int producerId, SaveBatchRequestDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            ValidateProducerAndBatchIds(producerId, batchId);
            ValidateBatchCampaignFields(
                request.BaseProductId,
                request.DeliveryPointId,
                request.BatchName,
                request.Description,
                request.MinimumGoal,
                request.Deadline);

            if (request.Packages.Count == 0)
            {
                _logger.LogWarning(
                    "El productor {ProducerId} intentó actualizar el lote {BatchId} sin paquetes cerrados.",
                    producerId,
                    batchId);
                throw new ArgumentException(ErrorMessages.AtLeastOneClosedPackage);
            }

            ValidateUpdatePackages(request.Packages);
        }

        private static void ValidateProducerAndBatchIds(int producerId, int batchId)
        {
            if (producerId <= 0)
            {
                throw new UnauthorizedAccessException(ErrorMessages.BatchProducerUnauthorized);
            }

            if (batchId <= 0)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchId);
            }
        }

        private static void ValidateBatchCampaignFields(
            int baseProductId,
            int deliveryPointId,
            string batchName,
            string description,
            int minimumGoal,
            DateTime deadline)
        {
            if (baseProductId <= 0)
            {
                throw new ArgumentException(ErrorMessages.MustSelectValidBaseProduct);
            }

            if (deliveryPointId <= 0)
            {
                throw new ArgumentException(ErrorMessages.DeliveryPointInactiveOrNotFound);
            }

            if (string.IsNullOrWhiteSpace(batchName) || string.IsNullOrWhiteSpace(description))
            {
                throw new ArgumentException(ErrorMessages.RequiredFieldMissing);
            }

            if (batchName.Trim().Length is < 3 or > 150)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchData);
            }

            if (minimumGoal < 1)
            {
                throw new ArgumentException(ErrorMessages.InvalidMinimumGoal);
            }

            if (deadline <= DateTime.UtcNow)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchDeadline);
            }
        }

        private static void ValidateUpdatePackages(IReadOnlyCollection<SaveBatchPackageDto> packages)
        {
            var seenPackageIds = new HashSet<int>();
            var seenPackageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SaveBatchPackageDto package in packages)
            {
                ValidateSingleUpdatePackage(package, seenPackageIds, seenPackageNames);
            }
        }

        private static void ValidateSingleUpdatePackage(
            SaveBatchPackageDto package,
            HashSet<int> seenPackageIds,
            HashSet<string> seenPackageNames)
        {
            bool hasInvalidOrDuplicateId = package.PackageId is <= 0
                || (package.PackageId.HasValue && !seenPackageIds.Add(package.PackageId.Value));

            if (hasInvalidOrDuplicateId)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchPackageId);
            }

            bool hasInvalidFields = string.IsNullOrWhiteSpace(package.PackageName)
                || string.IsNullOrWhiteSpace(package.Content)
                || package.Price <= 0
                || package.AvailableQuantity < 0;

            if (hasInvalidFields)
            {
                throw new ArgumentException(ErrorMessages.InvalidBatchData);
            }

            if (!seenPackageNames.Add(package.PackageName.Trim()))
            {
                throw new ArgumentException(ErrorMessages.DuplicatePackageNames);
            }
        }
    }
}