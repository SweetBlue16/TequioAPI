using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Infrastructure.Helpers;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Repositories
{
    /// <summary>
    /// Executes read-only physical delivery preview and batch delivery history stored procedures.
    /// </summary>
    public sealed class DeliveryReadRepository : IDeliveryReadRepository
    {
        private readonly TequioDbContext _dbContext;
        private readonly ILogger<DeliveryReadRepository> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="DeliveryReadRepository"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="logger">Repository logger.</param>
        public DeliveryReadRepository(TequioDbContext dbContext, ILogger<DeliveryReadRepository> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<PreviewDeliveryResponseDto> PreviewPhysicalDeliveryAsync(
            string deliveryCode,
            int producerId,
            int? batchId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = BuildPreviewCommand(
                            connection,
                            deliveryCode,
                            producerId,
                            batchId);

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

                        if (!await reader.ReadAsync(cancellationToken))
                        {
                            throw new InvalidOperationException(ErrorMessages.DatabaseError);
                        }

                        PreviewDeliveryResponseDto preview = OrderDeliveryReaderMapper.MapPreviewHeader(reader);

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            preview.Packages = await OrderDeliveryReaderMapper.MapPreviewPackagesAsync(
                                reader,
                                cancellationToken);
                        }

                        return preview;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al previsualizar entrega física para el productor {ProducerId}.",
                    exception.Number,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<BatchDeliveriesResponseDto> GetBatchConfirmedDeliveriesAsync(
            int batchId,
            int producerId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = BuildBatchDeliveriesCommand(
                            connection,
                            batchId,
                            producerId);

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        BatchDeliveriesResponseDto response =
                            await OrderDeliveryReaderMapper.ReadBatchDeliveriesSummaryAsync(
                                reader,
                                cancellationToken);

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            response.Items = await OrderDeliveryReaderMapper.MapConfirmedDeliveryHeadersAsync(
                                reader,
                                cancellationToken);
                        }

                        if (response.Items.Count > 0 && await reader.NextResultAsync(cancellationToken))
                        {
                            await OrderDeliveryReaderMapper.AttachConfirmedDeliveryPackagesAsync(
                                reader,
                                response.Items,
                                cancellationToken);
                        }

                        return response;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar entregas confirmadas del lote {BatchId}.",
                    exception.Number,
                    batchId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        private static DbCommand BuildPreviewCommand(
            DbConnection connection,
            string deliveryCode,
            int producerId,
            int? batchId)
        {
            DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.USP_PreviewPhysicalDelivery";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter("@deliveryCode", SqlDbType.NVarChar, 50)
            {
                Value = deliveryCode.Trim()
            });
            command.Parameters.Add(new SqlParameter("@producerId", SqlDbType.Int)
            {
                Value = producerId
            });
            command.Parameters.Add(new SqlParameter("@batchId", SqlDbType.Int)
            {
                Value = batchId.HasValue && batchId.Value > 0 ? batchId.Value : DBNull.Value
            });

            return command;
        }

        private static DbCommand BuildBatchDeliveriesCommand(
            DbConnection connection,
            int batchId,
            int producerId)
        {
            DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.USP_GetBatchConfirmedDeliveries";
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add(new SqlParameter("@batchId", SqlDbType.Int)
            {
                Value = batchId
            });
            command.Parameters.Add(new SqlParameter("@producerId", SqlDbType.Int)
            {
                Value = producerId
            });

            return command;
        }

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