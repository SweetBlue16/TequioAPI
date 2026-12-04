using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Infrastructure.Helpers;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Repositories
{
    /// <summary>
    /// Executes batch stored procedures using ADO.NET over the centralized DbContext connection.
    /// </summary>
    public sealed class BatchRepository : IBatchRepository
    {
        private const string BatchId = "BatchId";
        private const string TotalAvailableQuantity = "TotalAvailableQuantity";
        private const string SoldQuantity = "SoldQuantity";
        private const string MinimumGoal = "MinimumGoal";
        private const string BatchName = "BatchName";
        private const string AtProducerId = "@producerId";
        private const string AtBatchId = "@batchId";
        
        private static readonly JsonSerializerOptions PackageJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly TequioDbContext _dbContext;
        private readonly ILogger<BatchRepository> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="BatchRepository"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="logger">Repository logger.</param>
        public BatchRepository(TequioDbContext dbContext, ILogger<BatchRepository> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<int> CreateBatchAsync(
            int producerId,
            CreateBatchRequestDto request,
            CancellationToken cancellationToken = default)
        {
            try
            {
                string packagesJson = JsonSerializer.Serialize(request.Packages, PackageJsonOptions);

                object? result = await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_CreateBatch";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.AddRange(BuildCreateBatchParameters(producerId, request, packagesJson));

                        return await command.ExecuteScalarAsync(cancellationToken);
                    },
                    cancellationToken);

                return result is null or DBNull
                    ? throw new InvalidOperationException(ErrorMessages.DatabaseError)
                    : Convert.ToInt32(result, CultureInfo.InvariantCulture);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al crear lote para el productor {ProducerId}.",
                    exception.Number,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<List<BatchSummaryResponseDto>> GetActiveBatchesAsync(
            BatchQueryFilterDto filter,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetActiveBatches";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@categoryId", SqlDbType.Int)
                        {
                            Value = filter.CategoryId.HasValue ? filter.CategoryId.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@search", SqlDbType.NVarChar, 150)
                        {
                            Value = string.IsNullOrWhiteSpace(filter.Search) ? DBNull.Value : filter.Search.Trim()
                        });
                        command.Parameters.Add(new SqlParameter("@deliveryPointId", SqlDbType.Int)
                        {
                            Value = filter.DeliveryPointId.HasValue ? filter.DeliveryPointId.Value : DBNull.Value
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        return await MapBatchSummariesAsync(reader, cancellationToken);
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogError(
                    exception,
                    "Error SQL {ErrorNumber} al consultar lotes activos.",
                    exception.Number);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<(List<BatchSummaryResponseDto> Batches, int TotalCount)> GetBatchesByProducerAsync(
            int producerId,
            int pageIndex,
            int pageSize,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetBatchesByProducer";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter(AtProducerId, SqlDbType.Int) { Value = producerId });
                        command.Parameters.Add(new SqlParameter("@pageIndex", SqlDbType.Int) { Value = pageIndex });
                        command.Parameters.Add(new SqlParameter("@pageSize", SqlDbType.Int) { Value = pageSize });

                        var totalCountParam = new SqlParameter("@totalCount", SqlDbType.Int)
                        {
                            Direction = ParameterDirection.Output
                        };
                        command.Parameters.Add(totalCountParam);

                        List<BatchSummaryResponseDto> batches;
                        await using (DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
                        {
                            batches = await MapProducerBatchSummariesAsync(reader, producerId, cancellationToken);
                        }

                        int totalCount = totalCountParam.Value is null or DBNull
                            ? 0
                            : Convert.ToInt32(totalCountParam.Value, CultureInfo.InvariantCulture);

                        return (batches, totalCount);
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar lotes del productor {ProducerId}.",
                    exception.Number,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<BatchDetailResponseDto?> GetBatchByIdAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetBatchById";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter(AtBatchId, SqlDbType.Int) { Value = batchId });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        BatchDetailResponseDto? detail = await MapBatchDetailAsync(reader, cancellationToken);

                        if (detail is null)
                        {
                            return null;
                        }

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            detail.Packages = await MapBatchPackagesAsync(reader, cancellationToken);
                        }

                        return detail;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar el detalle del lote {BatchId}.",
                    exception.Number,
                    batchId);
                throw SqlExceptionMapper.Map(exception);
            }
        }
        
        /// <inheritdoc />
        public async Task<BatchDetailResponseDto> UpdateBatchAsync(
            int batchId,
            int producerId,
            SaveBatchRequestDto dto,
            CancellationToken cancellationToken = default)
        {
            try
            {
                string packagesJson = JsonSerializer.Serialize(dto.Packages, PackageJsonOptions);

                BatchDetailResponseDto? updatedDetail = await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_UpdateBatch";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.AddRange(BuildUpdateBatchParameters(batchId, producerId, dto, packagesJson));

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        BatchDetailResponseDto? detail = await MapBatchDetailAsync(reader, cancellationToken);

                        if (detail is null)
                        {
                            return null;
                        }

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            detail.Packages = await MapBatchPackagesAsync(reader, cancellationToken);
                        }

                        return detail;
                    },
                    cancellationToken);

                return updatedDetail ?? throw new InvalidOperationException(ErrorMessages.DatabaseError);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al actualizar el lote {BatchId} del productor {ProducerId}.",
                    exception.Number,
                    batchId,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <summary>
        /// Builds the SQL parameters required by USP_UpdateBatch.
        /// </summary>
        private static SqlParameter[] BuildUpdateBatchParameters(
            int batchId,
            int producerId,
            SaveBatchRequestDto dto,
            string packagesJson)
        {
            return
            [
                new SqlParameter(AtBatchId, SqlDbType.Int) { Value = batchId },
                new SqlParameter(AtProducerId, SqlDbType.Int) { Value = producerId },
                new SqlParameter("@baseProductId", SqlDbType.Int) { Value = dto.BaseProductId },
                new SqlParameter("@deliveryPointId", SqlDbType.Int) { Value = dto.DeliveryPointId },
                new SqlParameter("@batchName", SqlDbType.NVarChar, 150) { Value = dto.BatchName.Trim() },
                new SqlParameter("@description", SqlDbType.NVarChar, -1) { Value = dto.Description.Trim() },
                new SqlParameter("@minimumGoal", SqlDbType.Int) { Value = dto.MinimumGoal },
                new SqlParameter("@deadline", SqlDbType.DateTime) { Value = dto.Deadline },
                new SqlParameter("@packages", SqlDbType.NVarChar, -1) { Value = packagesJson }
            ];
        }

        /// <inheritdoc />
        public async Task<BatchClosingResponseDto?> EvaluateBatchClosingAsync(
            int batchId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_EvaluateBatchClosing";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter(AtBatchId, SqlDbType.Int) { Value = batchId });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        return await MapBatchClosingAsync(reader, cancellationToken);
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al evaluar el cierre del lote {BatchId}.",
                    exception.Number,
                    batchId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task CancelBatchAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_CancelBatch";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter(AtBatchId, SqlDbType.Int) { Value = batchId });
                        command.Parameters.Add(new SqlParameter(AtProducerId, SqlDbType.Int) { Value = producerId });

                        return await command.ExecuteNonQueryAsync(cancellationToken);
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al cancelar el lote {BatchId} del productor {ProducerId}.",
                    exception.Number,
                    batchId,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <summary>
        /// Builds the SQL parameters required by USP_CreateBatch.
        /// </summary>
        private static SqlParameter[] BuildCreateBatchParameters(
            int producerId,
            CreateBatchRequestDto request,
            string packagesJson)
        {
            return
            [
                new SqlParameter(AtProducerId, SqlDbType.Int) { Value = producerId },
                new SqlParameter("@baseProductId", SqlDbType.Int) { Value = request.BaseProductId },
                new SqlParameter("@deliveryPointId", SqlDbType.Int) { Value = request.DeliveryPointId },
                new SqlParameter("@batchName", SqlDbType.NVarChar, 150) { Value = request.BatchName.Trim() },
                new SqlParameter("@description", SqlDbType.NVarChar, -1) { Value = request.Description.Trim() },
                new SqlParameter("@minimumGoal", SqlDbType.Int) { Value = request.MinimumGoal },
                new SqlParameter("@deadline", SqlDbType.DateTime) { Value = request.Deadline },
                new SqlParameter("@packages", SqlDbType.NVarChar, -1) { Value = packagesJson }
            ];
        }

        /// <summary>
        /// Projects rows from USP_GetActiveBatches into summary DTOs.
        /// </summary>
        private static async Task<List<BatchSummaryResponseDto>> MapBatchSummariesAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            var batches = new List<BatchSummaryResponseDto>();

            while (await reader.ReadAsync(cancellationToken))
            {
                int imageUrlOrdinal = reader.GetOrdinal("BaseProductImageUrl");
                int minPriceOrdinal = reader.GetOrdinal("MinPackagePrice");

                batches.Add(new BatchSummaryResponseDto
                {
                    BatchId = reader.GetInt32(reader.GetOrdinal(BatchId)),
                    BatchName = reader.GetString(reader.GetOrdinal(BatchName)),
                    Description = reader.GetString(reader.GetOrdinal("Description")),
                    MinimumGoal = reader.GetInt32(reader.GetOrdinal(MinimumGoal)),
                    SoldQuantity = reader.GetInt32(reader.GetOrdinal(SoldQuantity)),
                    GoalPercentage = reader.GetDecimal(reader.GetOrdinal("GoalPercentage")),
                    TotalAvailableQuantity = reader.GetInt32(reader.GetOrdinal(TotalAvailableQuantity)),
                    PackageCount = reader.GetInt32(reader.GetOrdinal("PackageCount")),
                    MinPackagePrice = reader.IsDBNull(minPriceOrdinal) ? null : reader.GetDecimal(minPriceOrdinal),
                    Deadline = reader.GetDateTime(reader.GetOrdinal("Deadline")),
                    Status = reader.GetString(reader.GetOrdinal("Status")),
                    PublicationDate = reader.GetDateTime(reader.GetOrdinal("PublicationDate")),
                    BaseProductId = reader.GetInt32(reader.GetOrdinal("BaseProductId")),
                    BaseProductName = reader.GetString(reader.GetOrdinal("BaseProductName")),
                    BaseProductShortDescription = reader.GetString(reader.GetOrdinal("BaseProductShortDescription")),
                    BaseProductImageUrl = reader.IsDBNull(imageUrlOrdinal) ? null : reader.GetString(imageUrlOrdinal),
                    MeasurementUnit = reader.GetString(reader.GetOrdinal("MeasurementUnit")),
                    CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                    CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                    ProducerId = reader.GetInt32(reader.GetOrdinal("ProducerId")),
                    ProducerName = reader.GetString(reader.GetOrdinal("ProducerName")),
                    DeliveryPointId = reader.GetInt32(reader.GetOrdinal("DeliveryPointId")),
                    DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                    DeliveryPointCity = reader.GetString(reader.GetOrdinal("DeliveryPointCity")),
                    DeliveryPointNeighborhood = reader.GetString(reader.GetOrdinal("DeliveryPointNeighborhood"))
                });
            }

            return batches;
        }

        private static async Task<List<BatchSummaryResponseDto>> MapProducerBatchSummariesAsync(
            DbDataReader reader,
            int producerId,
            CancellationToken cancellationToken)
        {
            var batches = new List<BatchSummaryResponseDto>();

            while (await reader.ReadAsync(cancellationToken))
            {
                int imageUrlOrdinal = reader.GetOrdinal("BaseProductImageUrl");
                int minPriceOrdinal = reader.GetOrdinal("MinPackagePrice");

                batches.Add(new BatchSummaryResponseDto
                {
                    BatchId = reader.GetInt32(reader.GetOrdinal(BatchId)),
                    BatchName = reader.GetString(reader.GetOrdinal(BatchName)),
                    Description = reader.GetString(reader.GetOrdinal("Description")),
                    MinimumGoal = reader.GetInt32(reader.GetOrdinal(MinimumGoal)),
                    SoldQuantity = reader.GetInt32(reader.GetOrdinal(SoldQuantity)),
                    GoalPercentage = reader.GetDecimal(reader.GetOrdinal("GoalPercentage")),
                    TotalAvailableQuantity = reader.GetInt32(reader.GetOrdinal(TotalAvailableQuantity)),
                    PackageCount = reader.GetInt32(reader.GetOrdinal("PackageCount")),
                    MinPackagePrice = reader.IsDBNull(minPriceOrdinal) ? null : reader.GetDecimal(minPriceOrdinal),
                    Deadline = reader.GetDateTime(reader.GetOrdinal("Deadline")),
                    Status = reader.GetString(reader.GetOrdinal("Status")),
                    PublicationDate = reader.GetDateTime(reader.GetOrdinal("PublicationDate")),
                    BaseProductId = reader.GetInt32(reader.GetOrdinal("BaseProductId")),
                    BaseProductName = reader.GetString(reader.GetOrdinal("BaseProductName")),
                    BaseProductImageUrl = reader.IsDBNull(imageUrlOrdinal) ? null : reader.GetString(imageUrlOrdinal),
                    MeasurementUnit = reader.GetString(reader.GetOrdinal("MeasurementUnit")),
                    ProducerId = producerId,
                    DeliveryPointId = reader.GetInt32(reader.GetOrdinal("DeliveryPointId")),
                    DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                    DeliveryPointCity = reader.GetString(reader.GetOrdinal("DeliveryPointCity")),
                    DeliveryPointNeighborhood = reader.GetString(reader.GetOrdinal("DeliveryPointNeighborhood"))
                });
            }

            return batches;
        }

        /// <summary>
        /// Projects the first result set of USP_GetBatchById into a detail DTO.
        /// </summary>
        private static async Task<BatchDetailResponseDto?> MapBatchDetailAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            int imageUrlOrdinal = reader.GetOrdinal("BaseProductImageUrl");
            int localityOrdinal = reader.GetOrdinal("ProducerLocality");
            int referencesOrdinal = reader.GetOrdinal("DeliveryPointReferences");

            return new BatchDetailResponseDto
            {
                BatchId = reader.GetInt32(reader.GetOrdinal(BatchId)),
                BatchName = reader.GetString(reader.GetOrdinal(BatchName)),
                Description = reader.GetString(reader.GetOrdinal("Description")),
                MinimumGoal = reader.GetInt32(reader.GetOrdinal(MinimumGoal)),
                SoldQuantity = reader.GetInt32(reader.GetOrdinal(SoldQuantity)),
                GoalPercentage = reader.GetDecimal(reader.GetOrdinal("GoalPercentage")),
                TotalAvailableQuantity = reader.GetInt32(reader.GetOrdinal(TotalAvailableQuantity)),
                Deadline = reader.GetDateTime(reader.GetOrdinal("Deadline")),
                Status = reader.GetString(reader.GetOrdinal("Status")),
                PublicationDate = reader.GetDateTime(reader.GetOrdinal("PublicationDate")),
                BaseProductId = reader.GetInt32(reader.GetOrdinal("BaseProductId")),
                BaseProductName = reader.GetString(reader.GetOrdinal("BaseProductName")),
                BaseProductShortDescription = reader.GetString(reader.GetOrdinal("BaseProductShortDescription")),
                BaseProductImageUrl = reader.IsDBNull(imageUrlOrdinal) ? null : reader.GetString(imageUrlOrdinal),
                MeasurementUnit = reader.GetString(reader.GetOrdinal("MeasurementUnit")),
                CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                ProducerId = reader.GetInt32(reader.GetOrdinal("ProducerId")),
                ProducerName = reader.GetString(reader.GetOrdinal("ProducerName")),
                ProducerLocality = reader.IsDBNull(localityOrdinal) ? null : reader.GetString(localityOrdinal),
                DeliveryPointId = reader.GetInt32(reader.GetOrdinal("DeliveryPointId")),
                DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                DeliveryPointStreet = reader.GetString(reader.GetOrdinal("DeliveryPointStreet")),
                DeliveryPointNumber = reader.GetString(reader.GetOrdinal("DeliveryPointNumber")),
                DeliveryPointNeighborhood = reader.GetString(reader.GetOrdinal("DeliveryPointNeighborhood")),
                DeliveryPointCity = reader.GetString(reader.GetOrdinal("DeliveryPointCity")),
                DeliveryPointZipCode = reader.GetString(reader.GetOrdinal("DeliveryPointZipCode")),
                DeliveryPointReferences = reader.IsDBNull(referencesOrdinal) ? null : reader.GetString(referencesOrdinal),
                DeliveryPointBusinessHours = reader.GetString(reader.GetOrdinal("DeliveryPointBusinessHours")),
                DeliveryPointLatitude = reader.GetDecimal(reader.GetOrdinal("DeliveryPointLatitude")),
                DeliveryPointLongitude = reader.GetDecimal(reader.GetOrdinal("DeliveryPointLongitude"))
            };
        }

        /// <summary>
        /// Projects the second result set of USP_GetBatchById into package DTOs.
        /// </summary>
        private static async Task<List<BatchPackageResponseDto>> MapBatchPackagesAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            var packages = new List<BatchPackageResponseDto>();

            while (await reader.ReadAsync(cancellationToken))
            {
                packages.Add(new BatchPackageResponseDto
                {
                    PackageId = reader.GetInt32(reader.GetOrdinal("PackageId")),
                    BatchId = reader.GetInt32(reader.GetOrdinal(BatchId)),
                    PackageName = reader.GetString(reader.GetOrdinal("PackageName")),
                    Content = reader.GetString(reader.GetOrdinal("Content")),
                    Price = reader.GetDecimal(reader.GetOrdinal("Price")),
                    AvailableQuantity = reader.GetInt32(reader.GetOrdinal("AvailableQuantity"))
                });
            }

            return packages;
        }

        /// <summary>
        /// Projects the result row of USP_EvaluateBatchClosing into a closing DTO.
        /// </summary>
        private static async Task<BatchClosingResponseDto?> MapBatchClosingAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new BatchClosingResponseDto
            {
                BatchId = reader.GetInt32(reader.GetOrdinal(BatchId)),
                BatchName = reader.GetString(reader.GetOrdinal(BatchName)),
                PreviousStatus = reader.GetString(reader.GetOrdinal("PreviousStatus")),
                NewStatus = reader.GetString(reader.GetOrdinal("NewStatus")),
                MinimumGoal = reader.GetInt32(reader.GetOrdinal(MinimumGoal)),
                SoldQuantity = reader.GetInt32(reader.GetOrdinal(SoldQuantity)),
                TotalAvailableQuantity = reader.GetInt32(reader.GetOrdinal(TotalAvailableQuantity)),
                EvaluatedAtUtc = reader.GetDateTime(reader.GetOrdinal("EvaluatedAtUtc")),
                StatusChanged = true
            };
        }

        /// <summary>
        /// Manages opening, executing, and safely closing the underlying database connection.
        /// </summary>
        private async Task<TResult> ExecuteWithConnectionAsync<TResult>(
            Func<DbConnection, Task<TResult>> operation,
            CancellationToken cancellationToken)
        {
            DbConnection connection = _dbContext.Database.GetDbConnection();
            bool shouldCloseConnection = connection.State != ConnectionState.Open;

            if (shouldCloseConnection)
            {
                await connection.OpenAsync(cancellationToken);
            }

            try
            {
                return await operation(connection);
            }
            finally
            {
                if (shouldCloseConnection)
                {
                    await connection.CloseAsync();
                }
            }
        }
    }
}