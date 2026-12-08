using Microsoft.Extensions.Logging.Abstractions;
using Tequio.Infrastructure.Models;
using Tequio.Infrastructure.Repositories;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Metrics;

[Collection("DatabaseCollection")]
public sealed class DashboardRangeTest(DatabaseFixture fixture)
{
    [Fact]
    public async Task TestRevenueWithPartialMonthShouldIsolateOwnersAndIncludeOnlySettledSalesInsideRange()
    {
        await using var db = fixture.CreateDbContext();
        var first = await BatchRepositoryTest.SeedCheckoutAsync(db, 7, 8);
        var second = await BatchRepositoryTest.SeedCheckoutAsync(db, 7, 8);
        DateTime day = new(2041, 7, 16);
        async Task AddOrder((User Buyer, Batch Batch, Package Package) seed, int offset, decimal price, int quantity, string status)
        {
            var order = new Order
            {
                BuyerId = seed.Buyer.Id, BatchId = seed.Batch.Id, TransactionDate = day.AddHours(20).AddDays(offset),
                PaymentStatus = status, DeliveryStatus = "Pending", TotalPaid = quantity * price,
                OrderDetails = [new OrderDetail { PackageId = seed.Package.Id, Quantity = quantity, UnitPrice = price }]
            };
            db.Orders.Add(order);
            await db.SaveChangesAsync();
        }
        await AddOrder(first, 0, 12.75m, 2, "Paid");
        await AddOrder(second, 0, 3.99m, 3, "Paid");
        await AddOrder(first, -1, 100m, 1, "Paid");
        await AddOrder(first, 0, 250m, 1, "Pending");
        var metrics = new MetricsRepository(db, NullLogger<MetricsRepository>.Instance);
        var end = day.AddDays(1).AddMilliseconds(-3);

        var own = await metrics.GetProducerDashboardAsync(first.Batch.ProducerId, day, end);
        var global = await metrics.GetAdminDashboardAsync(day, end, null);
        var empty = await metrics.GetProducerDashboardAsync(first.Batch.ProducerId, day.AddDays(2), day.AddDays(3));

        Assert.Equal(25.50m, own.Summary.ConfirmedRevenue);
        Assert.Equal(25.50m, Assert.Single(own.Breakdown).ConfirmedRevenue);
        Assert.Equal(2, own.Summary.SoldPackageCount);
        Assert.Equal(37.47m, global.Summary.ConfirmedTransactionVolume);
        Assert.Equal(37.47m, global.Breakdown.Sum(row => row.ConfirmedTransactionVolume));
        Assert.Equal(2, global.Summary.PaidOrderCount);
        Assert.Equal(1, global.Summary.PendingPaymentOrderCount);
        Assert.Equal(0m, empty.Summary.ConfirmedRevenue);
        Assert.Empty(empty.Breakdown);
    }
}
