using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using System.Data.Common;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Repositories;
using Tequio.Infrastructure.Helpers;
using Tequio.Infrastructure.Models;

namespace Tequio.Infrastructure.Repositories
{
    /// <summary>
    /// Executes SQL Server stored procedures for atomic stock reservation, payment confirmation,
    /// stock reversion, buyer order history, and physical delivery validation.
    /// </summary>
    public sealed class OrderRepository : IOrderRepository
    {
        private readonly TequioDbContext _dbContext;
        private readonly ILogger<OrderRepository> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="OrderRepository"/> class.
        /// </summary>
        /// <param name="dbContext">Application database context.</param>
        /// <param name="logger">Repository logger.</param>
        public OrderRepository(TequioDbContext dbContext, ILogger<OrderRepository> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<AtomicOrderResultDto> CreateOrderAtomicAsync(
            int buyerId,
            CreateOrderRequestDto request,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_CreateOrderAtomic";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@buyerId", SqlDbType.Int)
                        {
                            Value = buyerId
                        });
                        command.Parameters.Add(new SqlParameter("@batchId", SqlDbType.Int)
                        {
                            Value = request.BatchId
                        });
                        command.Parameters.Add(new SqlParameter("@packages", SqlDbType.Structured)
                        {
                            TypeName = "dbo.OrderPackageItemType",
                            Value = BuildPackagesTable(request.Packages)
                        });
                        command.Parameters.Add(new SqlParameter("@paymentReference", SqlDbType.NVarChar, 255)
                        {
                            Value = string.IsNullOrWhiteSpace(request.PaymentReference)
                                ? DBNull.Value
                                : request.PaymentReference.Trim()
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

                        if (!await reader.ReadAsync(cancellationToken))
                        {
                            throw new InvalidOperationException(ErrorMessages.DatabaseError);
                        }

                        return new AtomicOrderResultDto
                        {
                            OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                            TotalPaid = reader.GetDecimal(reader.GetOrdinal("TotalPaid")),
                            DeliveryCode = reader.GetString(reader.GetOrdinal("DeliveryCode"))
                        };
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al crear orden atómica para el comprador {BuyerId} en lote {BatchId}.",
                    exception.Number,
                    buyerId,
                    request.BatchId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task ReleaseCancelledIntentAsync(int orderId, int buyerId, CancellationToken cancellationToken)
        {
            try
            {
                await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"EXEC dbo.USP_ReleaseCancelledIntent @orderId={orderId}, @buyerId={buyerId}", cancellationToken);
            }
            catch (SqlException error)
            {
                throw SqlExceptionMapper.Map(error);
            }
        }

        /// <inheritdoc />
        public async Task RevertOrderStockAsync(
            int orderId,
            string? failureReason,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_RevertOrderStock";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@orderId", SqlDbType.Int)
                        {
                            Value = orderId
                        });
                        command.Parameters.Add(new SqlParameter("@failureReason", SqlDbType.NVarChar, 255)
                        {
                            Value = string.IsNullOrWhiteSpace(failureReason)
                                ? DBNull.Value
                                : failureReason.Trim()
                        });

                        return await command.ExecuteNonQueryAsync(cancellationToken);
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogError(
                    exception,
                    "Error SQL {ErrorNumber} al revertir inventario de la orden {OrderId}.",
                    exception.Number,
                    orderId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<List<BuyerOrderHistoryDto>> GetOrdersByBuyerAsync(
            int buyerId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_GetOrdersByBuyer";
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@buyerId", SqlDbType.Int)
                        {
                            Value = buyerId
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
                        List<BuyerOrderHistoryDto> orders = await MapBuyerOrdersAsync(reader, cancellationToken);

                        if (orders.Count > 0 && await reader.NextResultAsync(cancellationToken))
                        {
                            await AttachOrderDetailsAsync(reader, orders, cancellationToken);
                        }

                        return orders;
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al consultar historial de órdenes del comprador {BuyerId}.",
                    exception.Number,
                    buyerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <inheritdoc />
        public async Task<ValidateDeliveryResponseDto> ValidatePhysicalDeliveryAsync(
            string deliveryCode,
            int producerId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_ValidatePhysicalDelivery";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@deliveryCode", SqlDbType.NVarChar, 50)
                        {
                            Value = deliveryCode.Trim()
                        });
                        command.Parameters.Add(new SqlParameter("@producerId", SqlDbType.Int)
                        {
                            Value = producerId
                        });

                        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

                        if (!await reader.ReadAsync(cancellationToken))
                        {
                            throw new InvalidOperationException(ErrorMessages.DatabaseError);
                        }

                        return new ValidateDeliveryResponseDto
                        {
                            OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                            BatchId = reader.GetInt32(reader.GetOrdinal("BatchId")),
                            BuyerId = reader.GetInt32(reader.GetOrdinal("BuyerId")),
                            DeliveryCode = reader.GetString(reader.GetOrdinal("DeliveryCode")),
                            DeliveryStatus = reader.GetString(reader.GetOrdinal("DeliveryStatus")),
                            DeliveryValidationDate = reader.GetDateTime(reader.GetOrdinal("DeliveryValidationDate")),
                            Message = "La entrega física se validó correctamente."
                        };
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al validar entrega física para el productor {ProducerId}.",
                    exception.Number,
                    producerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }

        /// <summary>
        /// Builds the DataTable matching dbo.OrderPackageItemType for TVP execution.
        /// </summary>
        private static DataTable BuildPackagesTable(IEnumerable<OrderPackageItemDto> packages)
        {
            var table = new DataTable();
            table.Columns.Add("PackageId", typeof(int));
            table.Columns.Add("Quantity", typeof(int));

            foreach (OrderPackageItemDto item in packages)
            {
                table.Rows.Add(item.PackageId, item.Quantity);
            }

            return table;
        }

        /// <summary>
        /// Maps the first result set of USP_GetOrdersByBuyer into order history DTOs.
        /// </summary>
        private static async Task<List<BuyerOrderHistoryDto>> MapBuyerOrdersAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            var orders = new List<BuyerOrderHistoryDto>();

            while (await reader.ReadAsync(cancellationToken))
            {
                int paymentRefOrdinal = reader.GetOrdinal("PaymentReference");
                int deliveryCodeOrdinal = reader.GetOrdinal("DeliveryCode");
                int validationDateOrdinal = reader.GetOrdinal("DeliveryValidationDate");

                orders.Add(new BuyerOrderHistoryDto
                {
                    ReceiptAvailable = reader.GetBoolean(reader.GetOrdinal("ReceiptAvailable")),
                    OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                    BatchId = reader.GetInt32(reader.GetOrdinal("BatchId")),
                    BatchName = reader.GetString(reader.GetOrdinal("BatchName")),
                    BaseProductName = reader.GetString(reader.GetOrdinal("BaseProductName")),
                    ProducerName = reader.GetString(reader.GetOrdinal("ProducerName")),
                    DeliveryPointName = reader.GetString(reader.GetOrdinal("DeliveryPointName")),
                    DeliveryPointAddress = reader.GetString(reader.GetOrdinal("DeliveryPointAddress")),
                    TransactionDate = reader.GetDateTime(reader.GetOrdinal("TransactionDate")),
                    TotalPaid = reader.GetDecimal(reader.GetOrdinal("TotalPaid")),
                    PaymentStatus = reader.GetString(reader.GetOrdinal("PaymentStatus")),
                    PaymentReference = reader.IsDBNull(paymentRefOrdinal)
                        ? null
                        : reader.GetString(paymentRefOrdinal),
                    DeliveryCode = reader.IsDBNull(deliveryCodeOrdinal)
                        ? null
                        : reader.GetString(deliveryCodeOrdinal),
                    DeliveryStatus = reader.GetString(reader.GetOrdinal("DeliveryStatus")),
                    DeliveryValidationDate = reader.IsDBNull(validationDateOrdinal)
                        ? null
                        : reader.GetDateTime(validationDateOrdinal)
                });
            }

            return orders;
        }

        /// <summary>
        /// Maps the second result set of USP_GetOrdersByBuyer and attaches details to parent orders.
        /// </summary>
        private static async Task AttachOrderDetailsAsync(
            DbDataReader reader,
            List<BuyerOrderHistoryDto> orders,
            CancellationToken cancellationToken)
        {
            Dictionary<int, BuyerOrderHistoryDto> ordersById = orders.ToDictionary(o => o.OrderId);

            while (await reader.ReadAsync(cancellationToken))
            {
                int orderId = reader.GetInt32(reader.GetOrdinal("OrderId"));

                if (!ordersById.TryGetValue(orderId, out BuyerOrderHistoryDto? parentOrder))
                {
                    continue;
                }

                parentOrder.Details.Add(new OrderDetailResponseDto
                {
                    OrderDetailId = reader.GetInt32(reader.GetOrdinal("OrderDetailId")),
                    OrderId = orderId,
                    PackageId = reader.GetInt32(reader.GetOrdinal("PackageId")),
                    PackageName = reader.GetString(reader.GetOrdinal("PackageName")),
                    Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                    UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice")),
                    Subtotal = reader.GetDecimal(reader.GetOrdinal("Subtotal"))
                });
            }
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

        /// <inheritdoc />
        public async Task ConfirmOrderPaymentAsync(
            int orderId,
            int buyerId,
            string paymentIntentId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await ExecuteWithConnectionAsync(
                    async connection =>
                    {
                        await using DbCommand command = connection.CreateCommand();
                        command.CommandText = "dbo.USP_ConfirmOrderPayment";
                        command.CommandType = CommandType.StoredProcedure;

                        command.Parameters.Add(new SqlParameter("@orderId", SqlDbType.Int)
                        {
                            Value = orderId
                        });
                        command.Parameters.Add(new SqlParameter("@buyerId", SqlDbType.Int)
                        {
                            Value = buyerId
                        });
                        command.Parameters.Add(new SqlParameter("@paymentIntentId", SqlDbType.NVarChar, 255)
                        {
                            Value = paymentIntentId.Trim()
                        });

                        return await command.ExecuteNonQueryAsync(cancellationToken);
                    },
                    cancellationToken);
            }
            catch (SqlException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Error SQL {ErrorNumber} al confirmar el pago de la orden {OrderId} para el comprador {BuyerId}.",
                    exception.Number,
                    orderId,
                    buyerId);
                throw SqlExceptionMapper.Map(exception);
            }
        }
    }
}