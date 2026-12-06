using System.Data.Common;
using Tequio.Domain.Dtos;

namespace Tequio.Infrastructure.Helpers
{
    /// <summary>
    /// Maps ADO.NET data reader result sets for physical delivery preview and batch delivery history.
    /// </summary>
    internal static class OrderDeliveryReaderMapper
    {
        /// <summary>
        /// Maps the first result set of USP_PreviewPhysicalDelivery into the preview header DTO.
        /// </summary>
        internal static PreviewDeliveryResponseDto MapPreviewHeader(DbDataReader reader)
        {
            return new PreviewDeliveryResponseDto
            {
                OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                BatchId = reader.GetInt32(reader.GetOrdinal("BatchId")),
                BuyerId = reader.GetInt32(reader.GetOrdinal("BuyerId")),
                BuyerFullName = reader.GetString(reader.GetOrdinal("BuyerFullName")),
                DeliveryCode = reader.GetString(reader.GetOrdinal("DeliveryCode")),
                TotalPaid = reader.GetDecimal(reader.GetOrdinal("TotalPaid"))
            };
        }

        /// <summary>
        /// Maps the second result set of USP_PreviewPhysicalDelivery into package summary items.
        /// </summary>
        internal static async Task<List<DeliveryPackageSummaryDto>> MapPreviewPackagesAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            var packages = new List<DeliveryPackageSummaryDto>();

            while (await reader.ReadAsync(cancellationToken))
            {
                packages.Add(new DeliveryPackageSummaryDto
                {
                    PackageName = reader.GetString(reader.GetOrdinal("PackageName")),
                    Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                    UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice")),
                    Subtotal = reader.GetDecimal(reader.GetOrdinal("Subtotal"))
                });
            }

            return packages;
        }

        /// <summary>
        /// Reads completion counters from the first result set of USP_GetBatchConfirmedDeliveries.
        /// </summary>
        internal static async Task<BatchDeliveriesResponseDto> ReadBatchDeliveriesSummaryAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            var summary = new BatchDeliveriesResponseDto();

            if (await reader.ReadAsync(cancellationToken))
            {
                int deliveredOrdinal = reader.GetOrdinal("DeliveredOrders");
                summary.TotalPaidOrders = reader.GetInt32(reader.GetOrdinal("TotalPaidOrders"));
                summary.DeliveredOrders = reader.IsDBNull(deliveredOrdinal)
                    ? 0
                    : reader.GetInt32(deliveredOrdinal);
            }

            return summary;
        }

        /// <summary>
        /// Maps the second result set of USP_GetBatchConfirmedDeliveries into confirmed delivery headers.
        /// </summary>
        internal static async Task<List<ConfirmedDeliveryItemDto>> MapConfirmedDeliveryHeadersAsync(
            DbDataReader reader,
            CancellationToken cancellationToken)
        {
            var items = new List<ConfirmedDeliveryItemDto>();

            while (await reader.ReadAsync(cancellationToken))
            {
                items.Add(new ConfirmedDeliveryItemDto
                {
                    OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                    BuyerId = reader.GetInt32(reader.GetOrdinal("BuyerId")),
                    BuyerFullName = reader.GetString(reader.GetOrdinal("BuyerFullName")),
                    TotalPaid = reader.GetDecimal(reader.GetOrdinal("TotalPaid")),
                    DeliveryValidationDate = reader.GetDateTime(reader.GetOrdinal("DeliveryValidationDate"))
                });
            }

            return items;
        }

        /// <summary>
        /// Maps the third result set of USP_GetBatchConfirmedDeliveries and attaches packages to parent orders.
        /// </summary>
        internal static async Task AttachConfirmedDeliveryPackagesAsync(
            DbDataReader reader,
            List<ConfirmedDeliveryItemDto> items,
            CancellationToken cancellationToken)
        {
            Dictionary<int, ConfirmedDeliveryItemDto> itemsByOrderId = items.ToDictionary(item => item.OrderId);

            while (await reader.ReadAsync(cancellationToken))
            {
                int orderId = reader.GetInt32(reader.GetOrdinal("OrderId"));

                if (!itemsByOrderId.TryGetValue(orderId, out ConfirmedDeliveryItemDto? parent))
                {
                    continue;
                }

                parent.Packages.Add(new DeliveryPackageSummaryDto
                {
                    PackageName = reader.GetString(reader.GetOrdinal("PackageName")),
                    Quantity = reader.GetInt32(reader.GetOrdinal("Quantity"))
                });
            }
        }
    }
}