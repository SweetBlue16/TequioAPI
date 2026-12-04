using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Data.Common;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Infrastructure.Helpers;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Repositories
{
    /// <summary>
    /// Executes dashboard stored procedures using ADO.NET over TequioDbContext.
    /// </summary>
    public sealed class MetricsRepository : IMetricsRepository
    {
        private readonly TequioDbContext _dbContext;
        private readonly ILogger<MetricsRepository> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="MetricsRepository"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="logger">Repository logger.</param>
        public MetricsRepository(TequioDbContext dbContext, ILogger<MetricsRepository> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<ProducerDashboardResponseDto> GetProducerDashboardAsync(
            int producerId,
            DateTime? startDate,
            DateTime? endDate,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetProducerDashboard";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@producerId", SqlDbType.Int)
                        {
                            Value = producerId
                        });
                        command.Parameters.Add(new SqlParameter("@startDate", SqlDbType.DateTime)
                        {
                            Value = startDate.HasValue ? startDate.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@endDate", SqlDbType.DateTime)
                        {
                            Value = endDate.HasValue ? endDate.Value : DBNull.Value
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

                        ProducerDashboardResponseDto response = new()
                        {
                            ProducerId = producerId
                        };

                        if (await reader.ReadAsync(cancellationToken))
                        {
                            response.ProducerId = reader.GetInt32(reader.GetOrdinal("ProducerId"));
                            response.Summary = MapProducerKpiSummary(reader);
                        }

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            response.Breakdown = await MapProducerBreakdownAsync(reader, cancellationToken);
                        }

                        return response;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar métricas del productor {ProducerId}.",
                    exception.Number,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<AdminDashboardResponseDto> GetAdminDashboardAsync(
            DateTime? startDate,
            DateTime? endDate,
            int? categoryId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetAdminDashboard";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@startDate", SqlDbType.DateTime)
                        {
                            Value = startDate.HasValue ? startDate.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@endDate", SqlDbType.DateTime)
                        {
                            Value = endDate.HasValue ? endDate.Value : DBNull.Value
                        });
                        command.Parameters.Add(new SqlParameter("@categoryId", SqlDbType.Int)
                        {
                            Value = categoryId.HasValue ? categoryId.Value : DBNull.Value
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

                        AdminDashboardResponseDto response = new();

                        if (await reader.ReadAsync(cancellationToken))
                        {
                            response.Summary = MapAdminKpiSummary(reader);
                        }

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            response.Breakdown = await MapAdminBreakdownAsync(reader, cancellationToken);
                        }

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            response.UsersByRole = await MapUsersByRoleAsync(reader, cancellationToken);
                        }

                        if (await reader.NextResultAsync(cancellationToken))
                        {
                            response.DeliveryPointPerformance = await MapDeliveryPointPerformanceAsync(
                                reader,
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
                    "Error SQL {ErrorNumber} al consultar métricas globales de administración.",
                    exception.Number);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <summary>
        /// Maps the first result set of USP_GetProducerDashboard into a KPI summary DTO.
        /// </summary>
        private static ProducerKpiSummaryDto MapProducerKpiSummary(DbDataReader reader)
        {
            return new ProducerKpiSummaryDto
            {
                ConfirmedRevenue = reader.GetDecimal(reader.GetOrdinal("ConfirmedRevenue")),
                PaidOrderCount = reader.GetInt32(reader.GetOrdinal("PaidOrderCount")),
                SoldPackageCount = reader.GetInt32(reader.GetOrdinal("SoldPackageCount")),
                TotalBatchCount = reader.GetInt32(reader.GetOrdinal("TotalBatchCount")),
                ActiveBatchCount = reader.GetInt32(reader.GetOrdinal("ActiveBatchCount")),
                ConfirmedBatchCount = reader.GetInt32(reader.GetOrdinal("ConfirmedBatchCount")),
                CancelledBatchCount = reader.GetInt32(reader.GetOrdinal("CancelledBatchCount"))
            };
        }

        /// <summary>
        /// Maps the second result set of USP_GetProducerDashboard into breakdown items.
        /// </summary>
        private static async Task<List<ProducerMetricsBreakdownDto>> MapProducerBreakdownAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            List<ProducerMetricsBreakdownDto> items = new();

            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new ProducerMetricsBreakdownDto
                {
                    PeriodYear = reader.GetInt32(reader.GetOrdinal("PeriodYear")),
                    PeriodMonth = reader.GetInt32(reader.GetOrdinal("PeriodMonth")),
                    PeriodStartDate = reader.GetDateTime(reader.GetOrdinal("PeriodStartDate")),
                    CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                    CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                    BatchStatus = reader.GetString(reader.GetOrdinal("BatchStatus")),
                    ConfirmedRevenue = reader.GetDecimal(reader.GetOrdinal("ConfirmedRevenue")),
                    PaidOrderCount = reader.GetInt32(reader.GetOrdinal("PaidOrderCount")),
                    SoldPackageCount = reader.GetInt32(reader.GetOrdinal("SoldPackageCount")),
                    TotalBatchCount = reader.GetInt32(reader.GetOrdinal("TotalBatchCount")),
                    ActiveBatchCount = reader.GetInt32(reader.GetOrdinal("ActiveBatchCount")),
                    ConfirmedBatchCount = reader.GetInt32(reader.GetOrdinal("ConfirmedBatchCount")),
                    CancelledBatchCount = reader.GetInt32(reader.GetOrdinal("CancelledBatchCount"))
                });
            }

            return items;
        }

        /// <summary>
        /// Maps the first result set of USP_GetAdminDashboard into a global KPI summary DTO.
        /// </summary>
        private static AdminKpiSummaryDto MapAdminKpiSummary(DbDataReader reader)
        {
            return new AdminKpiSummaryDto
            {
                ConfirmedTransactionVolume = reader.GetDecimal(reader.GetOrdinal("ConfirmedTransactionVolume")),
                TotalOrderCount = reader.GetInt32(reader.GetOrdinal("TotalOrderCount")),
                PaidOrderCount = reader.GetInt32(reader.GetOrdinal("PaidOrderCount")),
                PendingPaymentOrderCount = reader.GetInt32(reader.GetOrdinal("PendingPaymentOrderCount")),
                CancelledOrFailedPaymentOrderCount = reader.GetInt32(
                    reader.GetOrdinal("CancelledOrFailedPaymentOrderCount")),
                DeliveredOrderCount = reader.GetInt32(reader.GetOrdinal("DeliveredOrderCount")),
                PendingDeliveryOrderCount = reader.GetInt32(reader.GetOrdinal("PendingDeliveryOrderCount")),
                SoldPackageCount = reader.GetInt32(reader.GetOrdinal("SoldPackageCount")),
                TotalBatchCount = reader.GetInt32(reader.GetOrdinal("TotalBatchCount")),
                ActiveBatchCount = reader.GetInt32(reader.GetOrdinal("ActiveBatchCount")),
                ConfirmedBatchCount = reader.GetInt32(reader.GetOrdinal("ConfirmedBatchCount")),
                CancelledBatchCount = reader.GetInt32(reader.GetOrdinal("CancelledBatchCount")),
                ActiveBuyerCount = reader.GetInt32(reader.GetOrdinal("ActiveBuyerCount")),
                ActiveProducerCount = reader.GetInt32(reader.GetOrdinal("ActiveProducerCount")),
                ActiveAdminCount = reader.GetInt32(reader.GetOrdinal("ActiveAdminCount")),
                ActiveMasterAdminCount = reader.GetInt32(reader.GetOrdinal("ActiveMasterAdminCount")),
                TotalActiveUserCount = reader.GetInt32(reader.GetOrdinal("TotalActiveUserCount"))
            };
        }

        /// <summary>
        /// Maps the second result set of USP_GetAdminDashboard into period/category breakdown items.
        /// </summary>
        private static async Task<List<AdminMetricsBreakdownDto>> MapAdminBreakdownAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            List<AdminMetricsBreakdownDto> items = new();

            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new AdminMetricsBreakdownDto
                {
                    PeriodYear = reader.GetInt32(reader.GetOrdinal("PeriodYear")),
                    PeriodMonth = reader.GetInt32(reader.GetOrdinal("PeriodMonth")),
                    PeriodStartDate = reader.GetDateTime(reader.GetOrdinal("PeriodStartDate")),
                    CategoryId = reader.GetInt32(reader.GetOrdinal("CategoryId")),
                    CategoryName = reader.GetString(reader.GetOrdinal("CategoryName")),
                    ConfirmedTransactionVolume = reader.GetDecimal(reader.GetOrdinal("ConfirmedTransactionVolume")),
                    TotalOrderCount = reader.GetInt32(reader.GetOrdinal("TotalOrderCount")),
                    PaidOrderCount = reader.GetInt32(reader.GetOrdinal("PaidOrderCount")),
                    PendingPaymentOrderCount = reader.GetInt32(reader.GetOrdinal("PendingPaymentOrderCount")),
                    CancelledOrFailedPaymentOrderCount = reader.GetInt32(
                        reader.GetOrdinal("CancelledOrFailedPaymentOrderCount")),
                    DeliveredOrderCount = reader.GetInt32(reader.GetOrdinal("DeliveredOrderCount")),
                    PendingDeliveryOrderCount = reader.GetInt32(reader.GetOrdinal("PendingDeliveryOrderCount")),
                    SoldPackageCount = reader.GetInt32(reader.GetOrdinal("SoldPackageCount")),
                    TotalBatchCount = reader.GetInt32(reader.GetOrdinal("TotalBatchCount")),
                    ActiveBatchCount = reader.GetInt32(reader.GetOrdinal("ActiveBatchCount")),
                    ConfirmedBatchCount = reader.GetInt32(reader.GetOrdinal("ConfirmedBatchCount")),
                    CancelledBatchCount = reader.GetInt32(reader.GetOrdinal("CancelledBatchCount"))
                });
            }

            return items;
        }

        /// <summary>
        /// Maps the third result set of USP_GetAdminDashboard into role-based user counts.
        /// </summary>
        private static async Task<List<RoleUserMetricsDto>> MapUsersByRoleAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            List<RoleUserMetricsDto> roles = new();

            while (await reader.ReadAsync(cancellationToken))
            {
                roles.Add(new RoleUserMetricsDto
                {
                    RoleId = reader.GetInt32(reader.GetOrdinal("RoleId")),
                    RoleName = reader.GetString(reader.GetOrdinal("RoleName")),
                    ActiveUserCount = reader.GetInt32(reader.GetOrdinal("ActiveUserCount")),
                    TotalUserCount = reader.GetInt32(reader.GetOrdinal("TotalUserCount"))
                });
            }

            return roles;
        }

        /// <summary>
        /// Maps an optional fourth result set of USP_GetAdminDashboard into delivery point performance metrics.
        /// </summary>
        private static async Task<List<DeliveryPointPerformanceDto>> MapDeliveryPointPerformanceAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            List<DeliveryPointPerformanceDto> deliveryPoints = new();

            while (await reader.ReadAsync(cancellationToken))
            {
                deliveryPoints.Add(new DeliveryPointPerformanceDto
                {
                    DeliveryPointId = reader.GetInt32(reader.GetOrdinal("DeliveryPointId")),
                    DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                    BatchCount = reader.GetInt32(reader.GetOrdinal("BatchCount")),
                    DeliveredOrderCount = reader.GetInt32(reader.GetOrdinal("DeliveredOrderCount")),
                    ConfirmedTransactionVolume = reader.GetDecimal(reader.GetOrdinal("ConfirmedTransactionVolume"))
                });
            }

            return deliveryPoints;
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