using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Infrastructure.Helpers;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Repositories
{
    /// <summary>
    /// Executes reporting stored procedures using ADO.NET over TequioDbContext.
    /// </summary>
    public sealed class ReportRepository : IReportRepository
    {
        private readonly TequioDbContext _dbContext;
        private readonly ILogger<ReportRepository> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="ReportRepository"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="logger">Repository logger.</param>
        public ReportRepository(TequioDbContext dbContext, ILogger<ReportRepository> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <inheritdoc />
        public Task<BuyerReceiptData?> GetBuyerReceiptAsync(int orderId, int buyerId, CancellationToken cancellationToken)
        {
            return _dbContext.Database.SqlQuery<BuyerReceiptData>(
                $"SELECT OrderId, BatchName, TotalPaid, TransactionDate FROM dbo.VW_EligibleBuyerReceipt WHERE OrderId={orderId} AND BuyerId={buyerId}")
                .SingleOrDefaultAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<DeliveryManifestRowDto>> GetDeliveryManifestAsync(
            int batchId,
            int? producerId,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetDeliveryManifest";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@batchId", SqlDbType.Int)
                        {
                            Value = batchId
                        });
                        command.Parameters.Add(new SqlParameter("@producerId", SqlDbType.Int)
                        {
                            Value = producerId.HasValue ? producerId.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@isAdmin", SqlDbType.Bit)
                        {
                            Value = isAdmin
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        List<DeliveryManifestRowDto> rows = new();

                        while (await reader.ReadAsync(cancellationToken))
                        {
                            rows.Add(MapDeliveryManifestRow(reader));
                        }

                        return (IReadOnlyList<DeliveryManifestRowDto>)rows;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar el manifiesto del lote {BatchId}.",
                    exception.Number,
                    batchId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<SalesReportRowDto>> GetSalesReportAsync(
            DateTime? startDate,
            DateTime? endDate,
            int? producerId,
            bool isAdmin,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetSalesReport";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@startDate", SqlDbType.DateTime)
                        {
                            Value = startDate.HasValue ? startDate.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@endDate", SqlDbType.DateTime)
                        {
                            Value = endDate.HasValue ? endDate.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@producerId", SqlDbType.Int)
                        {
                            Value = producerId.HasValue ? producerId.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@isAdmin", SqlDbType.Bit)
                        {
                            Value = isAdmin
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        List<SalesReportRowDto> rows = new();

                        while (await reader.ReadAsync(cancellationToken))
                        {
                            rows.Add(MapSalesReportRow(reader));
                        }

                        return (IReadOnlyList<SalesReportRowDto>)rows;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar el reporte de ventas (productor: {ProducerId}, admin: {IsAdmin}).",
                    exception.Number,
                    producerId,
                    isAdmin);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <summary>
        /// Maps a DbDataReader row from USP_GetDeliveryManifest into a DeliveryManifestRowDto.
        /// </summary>
        private static DeliveryManifestRowDto MapDeliveryManifestRow(DbDataReader reader)
        {
            return new DeliveryManifestRowDto
            {
                BatchId = reader.GetInt32(reader.GetOrdinal("BatchId")),
                BatchName = reader.GetString(reader.GetOrdinal("BatchName")),
                BatchStatus = reader.GetString(reader.GetOrdinal("BatchStatus")),
                BatchDeadline = reader.GetDateTime(reader.GetOrdinal("BatchDeadline")),
                BatchMinimumGoal = reader.GetInt32(reader.GetOrdinal("BatchMinimumGoal")),
                BaseProductName = reader.GetString(reader.GetOrdinal("BaseProductName")),
                MeasurementUnit = reader.GetString(reader.GetOrdinal("MeasurementUnit")),
                DeliveryPointId = reader.GetInt32(reader.GetOrdinal("DeliveryPointId")),
                DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                DeliveryPointAddress = reader.GetString(reader.GetOrdinal("DeliveryPointAddress")),
                DeliveryPointCity = reader.GetString(reader.GetOrdinal("DeliveryPointCity")),
                DeliveryPointBusinessHours = GetNullableString(reader, "DeliveryPointBusinessHours"),
                ProducerId = reader.GetInt32(reader.GetOrdinal("ProducerId")),
                ProducerFullName = reader.GetString(reader.GetOrdinal("ProducerFullName")),
                ProducerEmail = reader.GetString(reader.GetOrdinal("ProducerEmail")),
                ProducerPhoneNumber = GetNullableString(reader, "ProducerPhoneNumber"),
                OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                OrderFolio = reader.GetString(reader.GetOrdinal("OrderFolio")),
                BuyerId = reader.GetInt32(reader.GetOrdinal("BuyerId")),
                BuyerFullName = reader.GetString(reader.GetOrdinal("BuyerFullName")),
                BuyerEmail = reader.GetString(reader.GetOrdinal("BuyerEmail")),
                BuyerPhoneNumber = GetNullableString(reader, "BuyerPhoneNumber"),
                TransactionDate = reader.GetDateTime(reader.GetOrdinal("TransactionDate")),
                OrderDetailId = reader.GetInt32(reader.GetOrdinal("OrderDetailId")),
                PackageId = reader.GetInt32(reader.GetOrdinal("PackageId")),
                PackageName = reader.GetString(reader.GetOrdinal("PackageName")),
                PackageContent = reader.GetString(reader.GetOrdinal("PackageContent")),
                Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice")),
                LineSubtotal = reader.GetDecimal(reader.GetOrdinal("LineSubtotal")),
                OrderTotalPaid = reader.GetDecimal(reader.GetOrdinal("OrderTotalPaid")),
                PaymentStatus = reader.GetString(reader.GetOrdinal("PaymentStatus")),
                DeliveryStatus = reader.GetString(reader.GetOrdinal("DeliveryStatus")),
                DeliveryCode = GetNullableString(reader, "DeliveryCode"),
                DeliveryValidationDate = GetNullableDateTime(reader, "DeliveryValidationDate")
            };
        }

        /// <summary>
        /// Maps a DbDataReader row from USP_GetSalesReport into a SalesReportRowDto.
        /// </summary>
        private static SalesReportRowDto MapSalesReportRow(DbDataReader reader)
        {
            return new SalesReportRowDto
            {
                OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                OrderFolio = reader.GetString(reader.GetOrdinal("OrderFolio")),
                TransactionDate = reader.GetDateTime(reader.GetOrdinal("TransactionDate")),
                BatchId = reader.GetInt32(reader.GetOrdinal("BatchId")),
                BatchName = reader.GetString(reader.GetOrdinal("BatchName")),
                BaseProductName = reader.GetString(reader.GetOrdinal("BaseProductName")),
                ProducerId = reader.GetInt32(reader.GetOrdinal("ProducerId")),
                ProducerFullName = reader.GetString(reader.GetOrdinal("ProducerFullName")),
                BuyerFullName = reader.GetString(reader.GetOrdinal("BuyerFullName")),
                DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                PackageCount = reader.GetInt32(reader.GetOrdinal("PackageCount")),
                TotalPaid = reader.GetDecimal(reader.GetOrdinal("TotalPaid")),
                PaymentStatus = reader.GetString(reader.GetOrdinal("PaymentStatus")),
                DeliveryStatus = reader.GetString(reader.GetOrdinal("DeliveryStatus"))
            };
        }

        /// <summary>
        /// Safely reads a nullable string column by name.
        /// </summary>
        private static string? GetNullableString(DbDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }

        /// <summary>
        /// Safely reads a nullable DateTime column by name.
        /// </summary>
        private static DateTime? GetNullableDateTime(DbDataReader reader, string columnName)
        {
            int ordinal = reader.GetOrdinal(columnName);
            return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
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
