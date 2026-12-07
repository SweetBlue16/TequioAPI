using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Tequio.Domain.Constants;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Tequio.Infrastructure.Models;
using Tequio.Infrastructure.Repositories;
using Xunit;

namespace Tequio.Tests.Repositories;

[Collection("DatabaseCollection")]
public class BatchRepositoryTest(DatabaseFixture fixture)
{
    #region CreateBatchAsync

    [Theory]
    [InlineData(3, "Confirmed")]
    [InlineData(2, "Cancelled")]
    public async Task TestCloseWithExpiredBatchShouldCountPaidPackagesOnly(int paid, string expected)
    {
        await using var context = fixture.CreateDbContext();
        var (buyer, batch, package) = await SeedCheckoutAsync(context, -7, 4);
        batch.MinimumGoal = 3;
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context, BuyerId = buyer.Id, BatchId = batch.Id,
            PackageId = package.Id, Quantity = paid, UnitPrice = package.Price, PaymentStatus = "Paid"
        });
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context, BuyerId = buyer.Id, BatchId = batch.Id,
            PackageId = package.Id, Quantity = 1, UnitPrice = package.Price, PaymentStatus = "Pending"
        });
        var repository = CreateRepository(context);

        var result = await repository.EvaluateBatchClosingAsync(batch.Id);
        await context.Entry(batch).ReloadAsync();

        Assert.Equal(expected, result!.NewStatus);
        Assert.Equal(expected, batch.Status);
        Assert.Null(await repository.EvaluateBatchClosingAsync(batch.Id));
        Assert.Single(await context.Orders.Where(order => order.BatchId == batch.Id && order.PaymentStatus == "Paid").ToListAsync());
    }

    [Fact]
    public async Task TestReadHistoryWithMissingBuyerShouldRejectUnscopedQuery()
    {
        await using var context = fixture.CreateDbContext();
        var orders = new OrderRepository(context, NullLogger<OrderRepository>.Instance);

        var failure = await Assert.ThrowsAsync<ArgumentException>(() => orders.GetOrdersByBuyerAsync(0));

        Assert.Equal(Tequio.Domain.Constants.ErrorMessages.InvalidOrderData, failure.Message);
    }

    [Fact]
    public async Task TestCreateBatchWithValidDataShouldInsertBatchAndPackagesAndReturnNewId()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var repository = CreateRepository(context);

        var request = new CreateBatchRequestDto
        {
            BaseProductId = product.Id,
            DeliveryPointId = deliveryPoint.Id,
            BatchName = "  Lote Café Primavera  ",
            Description = "  Cosecha recién tostada  ",
            MinimumGoal = 5,
            Deadline = DateTime.UtcNow.AddDays(5),
            Packages =
            [
                new CreateBatchPackageDto
                {
                    PackageName = "Bolsa 500g",
                    Content = "500g de café en grano",
                    Price = 180.00m,
                    AvailableQuantity = 10
                }
            ]
        };

        var newBatchId = await repository.CreateBatchAsync(producer.Id, request);

        await using var assertContext = fixture.CreateDbContext();
        var createdBatch = await assertContext.Batches.FindAsync(newBatchId);
        var packageCount = await assertContext.Packages.CountAsync(p => p.BatchId == newBatchId);

        Assert.True(newBatchId > 0);
        Assert.NotNull(createdBatch);
        Assert.Equal(
            new { BatchName = "Lote Café Primavera", Status = "Active", PackageCount = 1 },
            new { createdBatch.BatchName, createdBatch.Status, PackageCount = packageCount });
    }

    [Fact]
    public async Task TestCreateBatchWhenProducerIsUnauthorizedShouldThrowUnauthorizedAccessException()
    {
        await using var context = fixture.CreateDbContext();
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var repository = CreateRepository(context);

        var request = new CreateBatchRequestDto
        {
            BaseProductId = product.Id,
            DeliveryPointId = deliveryPoint.Id,
            BatchName = "Lote No Autorizado",
            Description = "Descripción",
            MinimumGoal = 5,
            Deadline = DateTime.UtcNow.AddDays(5),
            Packages =
            [
                new CreateBatchPackageDto
                {
                    PackageName = "Paquete 1",
                    Content = "Contenido",
                    Price = 100.00m,
                    AvailableQuantity = 10
                }
            ]
        };

        // Raises ;THROW 50202
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => repository.CreateBatchAsync(buyer.Id, request));
    }

    [Fact]
    public async Task TestCreateBatchWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var request = new CreateBatchRequestDto
        {
            BaseProductId = 1,
            DeliveryPointId = 1,
            BatchName = "Lote Cancelado",
            Description = "Descripción",
            MinimumGoal = 5,
            Deadline = DateTime.UtcNow.AddDays(5),
            Packages = []
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.CreateBatchAsync(producerId: 1, request, cts.Token));
    }
    
    [Fact]
    public async Task TestCreateBatchWithInvalidDataShouldThrowArgumentException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var repository = CreateRepository(context);

        var request = new CreateBatchRequestDto
        {
            BaseProductId = product.Id,
            DeliveryPointId = deliveryPoint.Id,
            BatchName = "Lote Meta Inalcanzable",
            Description = "Inventario menor a la meta mínima",
            MinimumGoal = 20,
            Deadline = DateTime.UtcNow.AddDays(5),
            Packages =
            [
                new CreateBatchPackageDto
                {
                    PackageName = "Paquete Chico",
                    Content = "Contenido",
                    Price = 100.00m,
                    AvailableQuantity = 5
                }
            ]
        };

        // Raises ;THROW 50201
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.CreateBatchAsync(producer.Id, request));
    }

    [Fact]
    public async Task TestCreateBatchWhenBaseProductIsNotOwnedByProducerShouldThrowUnauthorizedAccessException()
    {
        await using var context = fixture.CreateDbContext();
        var owner = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var otherProducer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, owner.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var repository = CreateRepository(context);

        var request = new CreateBatchRequestDto
        {
            BaseProductId = product.Id,
            DeliveryPointId = deliveryPoint.Id,
            BatchName = "Lote Producto Ajeno",
            Description = "Descripción",
            MinimumGoal = 5,
            Deadline = DateTime.UtcNow.AddDays(5),
            Packages =
            [
                new CreateBatchPackageDto
                {
                    PackageName = "Paquete 1",
                    Content = "Contenido",
                    Price = 100.00m,
                    AvailableQuantity = 10
                }
            ]
        };

        // Raises ;THROW 50202 -> SqlExceptionMapper.Map
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => repository.CreateBatchAsync(otherProducer.Id, request));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TestCreateBatchWithUnavailableDeliveryPointShouldRejectPublication(bool pointExists)
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var point = await SeedDeliveryPointAsync(context);
        point.IsActive = false;
        await context.SaveChangesAsync();
        var repository = CreateRepository(context);

        var request = new CreateBatchRequestDto
        {
            BaseProductId = product.Id,
            DeliveryPointId = pointExists ? point.Id : int.MaxValue,
            BatchName = "Lote Sin Punto",
            Description = "Descripción",
            MinimumGoal = 5,
            Deadline = DateTime.UtcNow.AddDays(5),
            Packages =
            [
                new CreateBatchPackageDto
                {
                    PackageName = "Paquete 1",
                    Content = "Contenido",
                    Price = 100.00m,
                    AvailableQuantity = 10
                }
            ]
        };

        var error = await Assert.ThrowsAsync<ArgumentException>(
            () => repository.CreateBatchAsync(producer.Id, request));

        Assert.Equal(ErrorMessages.DeliveryPointInactiveOrNotFound, error.Message);
        Assert.False(await context.Batches.AnyAsync(batch => batch.BaseProductId == product.Id));
    }

    #endregion

    #region GetActiveBatchesAsync

    [Theory]
    [InlineData(-7, 4, ErrorMessages.OrderBatchNotAvailable)]
    [InlineData(7, 0, ErrorMessages.InsufficientOrderStock)]
    public async Task TestCreateOrderWithUnavailableBatchShouldRejectWithoutChangingStock(
        int deadlineOffsetDays, int stock, string expectedError)
    {
        await using var context = fixture.CreateDbContext();
        var (buyer, batch, package) = await SeedCheckoutAsync(context, deadlineOffsetDays, stock);
        var repository = new OrderRepository(context, NullLogger<OrderRepository>.Instance);
        var request = new CreateOrderRequestDto
        {
            BatchId = batch.Id,
            Packages = [new() { PackageId = package.Id, Quantity = 1 }]
        };

        var error = await Assert.ThrowsAsync<OrderConflictException>(
            () => repository.CreateOrderAtomicAsync(buyer.Id, request));

        Assert.Equal(expectedError, error.Message);
        await context.Entry(package).ReloadAsync();
        Assert.Equal(stock, package.AvailableQuantity);
        Assert.False(await context.Orders.AnyAsync(order => order.BatchId == batch.Id));
        Assert.False(await context.OrderDetails.AnyAsync(detail => detail.PackageId == package.Id));
    }

    [Fact]
    public async Task TestCreateOrderWithAvailableBatchShouldReserveSelectedQuantity()
    {
        await using var context = fixture.CreateDbContext();
        var (buyer, batch, package) = await SeedCheckoutAsync(context, 7, 4);
        var repository = new OrderRepository(context, NullLogger<OrderRepository>.Instance);
        var request = new CreateOrderRequestDto
        {
            BatchId = batch.Id,
            Packages = [new() { PackageId = package.Id, Quantity = 2 }]
        };

        var result = await repository.CreateOrderAtomicAsync(buyer.Id, request);

        await context.Entry(package).ReloadAsync();
        Assert.Equal(2, package.AvailableQuantity);
        var detail = await context.OrderDetails.SingleAsync(row => row.OrderId == result.OrderId);
        Assert.Equal(package.Id, detail.PackageId);
        Assert.Equal(2, detail.Quantity);
    }

    [Fact]
    public async Task TestGetBatchWithTwoPaidUnitsAndGoalOfThreeShouldReturnRoundedPercentage()
    {
        await using var context = fixture.CreateDbContext();
        var (buyer, batch, package) = await SeedCheckoutAsync(context, 7, 4);
        batch.MinimumGoal = 3;
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context, BuyerId = buyer.Id, BatchId = batch.Id,
            PackageId = package.Id, Quantity = 2, UnitPrice = package.Price, PaymentStatus = "Paid"
        });

        var result = await CreateRepository(context).GetBatchByIdAsync(batch.Id);

        Assert.NotNull(result);
        Assert.Equal(66.67m, result.GoalPercentage);
    }

    [Fact]
    public async Task TestRevertOrderWithFailedPaymentShouldRestoreStockOnlyOnce()
    {
        await using var context = fixture.CreateDbContext();
        var (buyer, batch, package) = await SeedCheckoutAsync(context, 7, 4);
        var orders = new OrderRepository(context, NullLogger<OrderRepository>.Instance);
        var request = new CreateOrderRequestDto
        {
            BatchId = batch.Id,
            Packages = [new() { PackageId = package.Id, Quantity = 2 }]
        };
        var receipt = await orders.CreateOrderAtomicAsync(buyer.Id, request);

        await orders.RevertOrderStockAsync(receipt.OrderId, "Pago rechazado");
        await Assert.ThrowsAsync<OrderConflictException>(() => orders.RevertOrderStockAsync(receipt.OrderId, null));

        await context.Entry(package).ReloadAsync();
        Assert.Equal(4, package.AvailableQuantity);
        var history = await orders.GetOrdersByBuyerAsync(buyer.Id);
        var order = Assert.Single(history);
        Assert.Equal(receipt.OrderId, order.OrderId);
        Assert.Equal("Failed", order.PaymentStatus);
        Assert.Equal(2, Assert.Single(order.Details).Quantity);
        Assert.Empty(await orders.GetOrdersByBuyerAsync(batch.ProducerId));
    }

    [Fact]
    public async Task TestValidateDeliveryWithPaidOrderShouldAllowOnlyOwnerAndConsumeCodeOnce()
    {
        await using var context = fixture.CreateDbContext();
        var (buyer, batch, package) = await SeedCheckoutAsync(context, 7, 4);
        var otherProducer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var orders = new OrderRepository(context, NullLogger<OrderRepository>.Instance);
        var receipt = await orders.CreateOrderAtomicAsync(buyer.Id, new CreateOrderRequestDto
        {
            BatchId = batch.Id,
            Packages = [new() { PackageId = package.Id, Quantity = 1 }]
        });
        var order = await context.Orders.SingleAsync(row => row.Id == receipt.OrderId);
        order.PaymentStatus = "Paid";
        batch.Status = "Confirmed";
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => orders.ValidatePhysicalDeliveryAsync("TQ-MISSING", batch.ProducerId));
        await Assert.ThrowsAsync<DeliveryOwnershipException>(
            () => orders.ValidatePhysicalDeliveryAsync(receipt.DeliveryCode, otherProducer.Id));
        var delivery = await orders.ValidatePhysicalDeliveryAsync(receipt.DeliveryCode, batch.ProducerId);

        Assert.Equal(receipt.OrderId, delivery.OrderId);
        Assert.Equal(buyer.Id, delivery.BuyerId);
        Assert.Equal("Delivered", delivery.DeliveryStatus);
        await Assert.ThrowsAsync<OrderConflictException>(
            () => orders.ValidatePhysicalDeliveryAsync(receipt.DeliveryCode, batch.ProducerId));
        var history = Assert.Single(await orders.GetOrdersByBuyerAsync(buyer.Id));
        Assert.NotNull(history.DeliveryValidationDate);
        Assert.Equal("Delivered", history.DeliveryStatus);
    }

    internal static async Task<(User Buyer, Batch Batch, Package Package)> SeedCheckoutAsync(
        TequioDbContext context, int deadlineOffsetDays, int stock)
    {
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var point = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context, BaseProductId = product.Id, ProducerId = producer.Id,
            DeliveryPointId = point.Id, Deadline = DateTime.UtcNow.AddDays(deadlineOffsetDays)
        });
        var package = await SeedPackageAsync(context, batch.Id, price: 10m, availableQuantity: stock);
        return (buyer, batch, package);
    }

    [Fact]
    public async Task TestGetActiveBatchesWithFiltersAndPopulatedFieldsShouldReturnMatchingBatchSummary()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id, imageUrl: "https://cdn.tequio.com/cafe.jpg");
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var uniqueSearch = $"MielUnica_{Guid.NewGuid():N}"[..18];
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId =  producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            BatchName = uniqueSearch
        });
        await SeedPackageAsync(context, batch.Id, price: 120.50m, availableQuantity: 8);

        var repository = CreateRepository(context);
        var filter = new BatchQueryFilterDto
        {
            CategoryId = category.Id,
            Search = $"  {uniqueSearch}  ",
            DeliveryPointId = deliveryPoint.Id
        };

        var results = await repository.GetActiveBatchesAsync(filter);

        var item = Assert.Single(results);
        Assert.Equal(
            new
            {
                BatchId = batch.Id,
                BaseProductImageUrl = product.ImageUrl,
                MinPackagePrice = (decimal?)120.50m,
                TotalAvailableQuantity = 8,
                PackageCount = 1
            },
            new
            {
                item.BatchId,
                item.BaseProductImageUrl,
                item.MinPackagePrice,
                item.TotalAvailableQuantity,
                item.PackageCount
            });
    }

    [Fact]
    public async Task TestGetActiveBatchesWithNullFiltersAndNullOptionalColumnsShouldMapNulls()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id, imageUrl: null);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId =  producer.Id,
            DeliveryPointId = deliveryPoint.Id,
        });
        var repository = CreateRepository(context);

        var results = await repository.GetActiveBatchesAsync(new BatchQueryFilterDto
        {
            CategoryId = null,
            Search = "   ",
            DeliveryPointId = null
        });

        var item = results.SingleOrDefault(b => b.BatchId == batch.Id);
        Assert.NotNull(item);
        Assert.Equal(
            new { BaseProductImageUrl = (string?)null, MinPackagePrice = (decimal?)null, PackageCount = 0 },
            new { item.BaseProductImageUrl, item.MinPackagePrice, item.PackageCount });
    }

    [Fact]
    public async Task TestGetActiveBatchesWhenSqlExceptionOccursShouldThrowMappedException()
    {
        await using var brokenContext = CreateBrokenContext();
        var repository = CreateRepository(brokenContext);

        await Assert.ThrowsAnyAsync<Exception>(
            () => repository.GetActiveBatchesAsync(new BatchQueryFilterDto()));
    }

    [Fact]
    public async Task TestGetActiveBatchesWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.GetActiveBatchesAsync(new BatchQueryFilterDto(), cts.Token));
    }

    #endregion

    #region GetBatchByIdAsync

    [Fact]
    public async Task TestGetBatchByIdWhenBatchExistsWithOptionalFieldsAndPackagesShouldReturnFullDetail()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true, locality: "Coatepec");
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id, imageUrl: "https://cdn.tequio.com/prod.jpg");
        var deliveryPoint = await SeedDeliveryPointAsync(context, references: "Frente al parque");
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
        });
        var package = await SeedPackageAsync(context, batch.Id, price: 95.00m, availableQuantity: 15);
        var repository = CreateRepository(context);

        var detail = await repository.GetBatchByIdAsync(batch.Id);

        Assert.NotNull(detail);
        Assert.Equal(
            new
            {
                BatchId = batch.Id,
                BaseProductImageUrl = product.ImageUrl,
                ProducerLocality = producer.Locality,
                DeliveryPointReferences = deliveryPoint.References
            },
            new
            {
                detail.BatchId,
                detail.BaseProductImageUrl,
                detail.ProducerLocality,
                detail.DeliveryPointReferences
            });
        Assert.Equal(package.Id, Assert.Single(detail.Packages).PackageId);
    }

    [Fact]
    public async Task TestGetBatchByIdWhenOptionalFieldsAreNullShouldReturnDetailWithNulls()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true, locality: null);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id, imageUrl: null);
        var deliveryPoint = await SeedDeliveryPointAsync(context, references: null);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });
        var repository = CreateRepository(context);

        var detail = await repository.GetBatchByIdAsync(batch.Id);

        Assert.NotNull(detail);
        Assert.Equal(
            new
            {
                BaseProductImageUrl = (string?)null,
                ProducerLocality = (string?)null,
                DeliveryPointReferences = (string?)null
            },
            new
            {
                detail.BaseProductImageUrl,
                detail.ProducerLocality,
                detail.DeliveryPointReferences
            });
        Assert.Empty(detail.Packages);
    }

    [Fact]
    public async Task TestGetBatchByIdWhenBatchDoesNotExistShouldThrowKeyNotFoundException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);

        // Raises ;THROW 50211
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => repository.GetBatchByIdAsync(batchId: 999999));
    }

    [Fact]
    public async Task TestGetBatchByIdWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.GetBatchByIdAsync(batchId: 1, cts.Token));
    }
    
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task TestGetBatchByIdWithInvalidBatchIdShouldThrowArgumentException(int invalidBatchId)
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);

        // Raises ;THROW 50210
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.GetBatchByIdAsync(invalidBatchId));
    }

    #endregion

    #region EvaluateBatchClosingAsync

    [Fact]
    public async Task TestEvaluateBatchClosingWhenBatchDeadlineExpiredShouldReturnClosingResult()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var expiredBatch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            Deadline = DateTime.UtcNow.AddDays(-1),
            Status = "Active"
        });
        var repository = CreateRepository(context);

        var result = await repository.EvaluateBatchClosingAsync(expiredBatch.Id);

        Assert.NotNull(result);
        Assert.Equal(
            new { BatchId = expiredBatch.Id, PreviousStatus = "Active", StatusChanged = true },
            new { result.BatchId, result.PreviousStatus, result.StatusChanged });
        Assert.NotEqual("Active", result.NewStatus);
    }

    [Fact]
    public async Task TestEvaluateBatchClosingWhenBatchIsStillOpenShouldReturnNull()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var activeBatch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            Deadline = DateTime.UtcNow.AddDays(5),
            Status = "Active"
        });
        await SeedPackageAsync(context, activeBatch.Id, price: 100.00m, availableQuantity: 10);

        var repository = CreateRepository(context);

        var result = await repository.EvaluateBatchClosingAsync(activeBatch.Id);

        Assert.Null(result);
    }

    [Theory]
    [InlineData(0)]       // ;THROW 50212 (@batchId <= 0)
    [InlineData(999999)]  // ;THROW 50212 (Batch not found)
    public async Task TestEvaluateBatchClosingWithInvalidOrNonExistentBatchIdShouldThrowKeyNotFoundException(int batchId)
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => repository.EvaluateBatchClosingAsync(batchId));
    }

    [Fact]
    public async Task TestEvaluateBatchClosingWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.EvaluateBatchClosingAsync(batchId: 1, cts.Token));
    }

    #endregion

    #region GetBatchesByProducerAsync

    [Fact]
    public async Task TestGetBatchesByProducerWhenBatchesExistShouldReturnPaginatedBatchesAndTotalCount()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var productWithImage = await SeedBaseProductAsync(context, producer.Id, category.Id, imageUrl: "https://cdn.tequio.com/img.jpg");
        var productWithoutImage = await SeedBaseProductAsync(context, producer.Id, category.Id, imageUrl: null);
        var deliveryPoint = await SeedDeliveryPointAsync(context);

        await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = productWithImage.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            PublicationDate = DateTime.UtcNow.AddDays(-3)
        });
        var middle = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = productWithoutImage.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            PublicationDate = DateTime.UtcNow.AddDays(-2)
        });
        var newest = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = productWithImage.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            PublicationDate = DateTime.UtcNow.AddDays(-1)
        });
        await SeedPackageAsync(context, newest.Id, price: 210.00m, availableQuantity: 5);

        var repository = CreateRepository(context);

        var (batches, totalCount) = await repository.GetBatchesByProducerAsync(producer.Id, pageIndex: 0, pageSize: 2);

        Assert.Equal(3, totalCount);
        Assert.Equal(
            [
                new { BatchId = newest.Id, BaseProductImageUrl = productWithImage.ImageUrl, MinPackagePrice = (decimal?)210.00m },
                new { BatchId = middle.Id, BaseProductImageUrl = (string?)null, MinPackagePrice = (decimal?)null }
            ],
            batches.Select(b => new { b.BatchId, b.BaseProductImageUrl, b.MinPackagePrice }).ToArray());
    }

    [Fact]
    public async Task TestGetBatchesByProducerWhenProducerHasNoBatchesShouldReturnEmptyListAndZeroTotal()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var repository = CreateRepository(context);

        var (batches, totalCount) = await repository.GetBatchesByProducerAsync(producer.Id, pageIndex: 0, pageSize: 10);

        Assert.Equal(0, totalCount);
        Assert.Empty(batches);
    }

    [Theory]
    [InlineData(-1, 10)]  // ;THROW 50213
    [InlineData(0, 0)]    // ;THROW 50214
    [InlineData(0, 101)]  // ;THROW 50215
    public async Task TestGetBatchesByProducerWithInvalidPaginationShouldThrowArgumentException(int pageIndex, int pageSize)
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);

        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.GetBatchesByProducerAsync(producerId: 1, pageIndex, pageSize));
    }

    [Fact]
    public async Task TestGetBatchesByProducerWhenConnectionIsAlreadyOpenShouldKeepConnectionOpen()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var repository = CreateRepository(context);

        // Covers branch shouldCloseConnection == false at ExecuteWithConnectionAsync
        await context.Database.OpenConnectionAsync();

        var (_, totalCount) = await repository.GetBatchesByProducerAsync(producer.Id, pageIndex: 0, pageSize: 10);

        Assert.Equal(0, totalCount);
        Assert.Equal(ConnectionState.Open, context.Database.GetDbConnection().State);
    }

    [Fact]
    public async Task TestGetBatchesByProducerWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.GetBatchesByProducerAsync(producerId: 1, pageIndex: 0, pageSize: 10, cts.Token));
    }

    #endregion

    #region UpdateBatchAsync

    [Fact]
    public async Task TestUpdateBatchWhenBatchHasNoOrdersShouldUpdateAllFieldsAndSyncPackages()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var originalProduct = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var newProduct = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var originalDeliveryPoint = await SeedDeliveryPointAsync(context);
        var newDeliveryPoint = await SeedDeliveryPointAsync(context);

        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = originalProduct.Id,
            ProducerId = producer.Id,
            DeliveryPointId = originalDeliveryPoint.Id
        });
        var packageToKeep = await SeedPackageAsync(context, batch.Id, price: 100.00m, availableQuantity: 5);
        await SeedPackageAsync(context, batch.Id, price: 200.00m, availableQuantity: 5);

        var repository = CreateRepository(context);
        var request = new SaveBatchRequestDto
        {
            BaseProductId = newProduct.Id,
            DeliveryPointId = newDeliveryPoint.Id,
            BatchName = "  Lote Actualizado  ",
            Description = "  Nueva descripción  ",
            MinimumGoal = 8,
            Deadline = DateTime.UtcNow.AddDays(10),
            Packages =
            [
                new SaveBatchPackageDto
                {
                    PackageId = packageToKeep.Id,
                    PackageName = "Bolsa 500g Editada",
                    Content = "Contenido actualizado",
                    Price = 150.00m,
                    AvailableQuantity = 6
                },
                new SaveBatchPackageDto
                {
                    PackageId = null,
                    PackageName = "Bolsa 1kg Nueva",
                    Content = "Nuevo paquete",
                    Price = 280.00m,
                    AvailableQuantity = 4
                }
            ]
        };

        var updated = await repository.UpdateBatchAsync(batch.Id, producer.Id, request);

        Assert.Equal(
            new
            {
                BatchId = batch.Id,
                BaseProductId = newProduct.Id,
                DeliveryPointId = newDeliveryPoint.Id,
                BatchName = "Lote Actualizado",
                MinimumGoal = 8
            },
            new
            {
                updated.BatchId,
                updated.BaseProductId,
                updated.DeliveryPointId,
                updated.BatchName,
                updated.MinimumGoal
            });
        Assert.Equal(2, updated.Packages.Count);
        Assert.Equal(
            new[] { "Bolsa 500g Editada", "Bolsa 1kg Nueva" },
            updated.Packages.Select(p => p.PackageName).ToArray());
    }

    [Fact]
    public async Task TestUpdateBatchWhenBatchHasActiveOrdersShouldAllowStockIncreaseAndNewPackage()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);

        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });
        var existingPackage = await SeedPackageAsync(context, batch.Id, price: 120.00m, availableQuantity: 4);
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context,
            BuyerId = buyer.Id,
            BatchId = batch.Id,
            PackageId = existingPackage.Id,
            Quantity = 6,
            UnitPrice = 120.00m,
            PaymentStatus = "Paid"
        });

        var repository = CreateRepository(context);
        var request = new SaveBatchRequestDto
        {
            BaseProductId = product.Id,
            DeliveryPointId = deliveryPoint.Id,
            BatchName = "Lote Con Pedidos Editado",
            Description = "Descripción actualizada",
            MinimumGoal = 12,
            Deadline = DateTime.UtcNow.AddDays(9),
            Packages =
            [
                new SaveBatchPackageDto
                {
                    PackageId = existingPackage.Id,
                    PackageName = "Paquete Protegido Renombrado",
                    Content = "Contenido actualizado",
                    Price = 120.00m,
                    AvailableQuantity = 6
                },
                new SaveBatchPackageDto
                {
                    PackageId = null,
                    PackageName = "Paquete Adicional",
                    Content = "Extra",
                    Price = 200.00m,
                    AvailableQuantity = 2
                }
            ]
        };

        var updated = await repository.UpdateBatchAsync(batch.Id, producer.Id, request);

        Assert.Equal("Lote Con Pedidos Editado", updated.BatchName);
        Assert.Equal(2, updated.Packages.Count);
        Assert.Equal(8, updated.TotalAvailableQuantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task TestUpdateBatchWithInvalidBatchIdShouldThrowArgumentException(int invalidBatchId)
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(baseProductId: 1, deliveryPointId: 1);

        // Raises ;THROW 50210
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.UpdateBatchAsync(invalidBatchId, producerId: 1, request));
    }

    [Fact]
    public async Task TestUpdateBatchWithInvalidCampaignDataShouldThrowArgumentException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(baseProductId: 1, deliveryPointId: 1);
        request.BatchName = "AB";

        // Raises ;THROW 50201
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.UpdateBatchAsync(batchId: 1, producerId: 1, request));
    }

    [Fact]
    public async Task TestUpdateBatchWithNonOwnedPackageIdShouldThrowArgumentException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPoint.Id);
        request.Packages[0].PackageId = 999999;

        // Raises ;THROW 50221
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenBatchDoesNotBelongToProducerShouldThrowKeyNotFoundException()
    {
        await using var context = fixture.CreateDbContext();
        var owner = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var otherProducer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, owner.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = owner.Id,
            DeliveryPointId = deliveryPoint.Id
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPoint.Id);

        // Raises ;THROW 50216
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => repository.UpdateBatchAsync(batch.Id, otherProducer.Id, request));
    }

    [Theory]
    [InlineData("Cancelled", 5)]
    [InlineData("Active", -1)]
    public async Task TestUpdateBatchWhenBatchIsNotActiveOrExpiredShouldThrowInvalidOperationException(
        string status,
        int deadlineOffsetDays)
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            Status = status,
            Deadline = DateTime.UtcNow.AddDays(deadlineOffsetDays)
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPoint.Id);

        // Raises ;THROW 50219
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenBatchHasOrdersAndChangesCoreFieldsShouldThrowInvalidOperationException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var otherProduct = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });
        var package = await SeedPackageAsync(context, batch.Id, price: 100.00m, availableQuantity: 10);
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context,
            BuyerId = buyer.Id,
            BatchId = batch.Id,
            PackageId = package.Id,
            Quantity = 2,
            UnitPrice = 100.00m,
            PaymentStatus = "Pending"
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(otherProduct.Id, deliveryPoint.Id, package.Id);

        // Raises ;THROW 50220
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenBaseProductIsNotOwnedByProducerShouldThrowUnauthorizedAccessException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var otherProducer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var ownProduct = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var foreignProduct = await SeedBaseProductAsync(context, otherProducer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = ownProduct.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(foreignProduct.Id, deliveryPoint.Id);

        // Raises ;THROW 50202
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenDeliveryPointDoesNotExistShouldThrowArgumentException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPointId: 999999);

        // Raises ;THROW 50203
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenDeletingPackageWithOrdersShouldThrowInvalidOperationException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });
        var orderedPackage = await SeedPackageAsync(context, batch.Id, price: 100.00m, availableQuantity: 10);
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context,
            BuyerId = buyer.Id,
            BatchId = batch.Id,
            PackageId = orderedPackage.Id,
            Quantity = 2,
            UnitPrice = 100.00m,
            PaymentStatus = "Paid"
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPoint.Id);

        // Raises ;THROW 50222 (omits orderedPackage.Id)
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Theory]
    [InlineData(150.00, 10)] // Price changed
    [InlineData(100.00, 5)]  // AvailableQuantity reduced
    public async Task TestUpdateBatchWhenModifyingLockedPackagePriceOrStockShouldThrowInvalidOperationException(
        decimal newPrice,
        int newAvailableQuantity)
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });
        var orderedPackage = await SeedPackageAsync(context, batch.Id, price: 100.00m, availableQuantity: 10);
        await SeedOrderWithDetailAsync(new OrderWithDetailSeedArguments
        {
            Context = context,
            BuyerId = buyer.Id,
            BatchId = batch.Id,
            PackageId = orderedPackage.Id,
            Quantity = 2,
            UnitPrice = 100.00m,
            PaymentStatus = "Paid"
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPoint.Id, orderedPackage.Id);
        request.Packages[0].Price = newPrice;
        request.Packages[0].AvailableQuantity = newAvailableQuantity;

        // Raises ;THROW 50222
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenTotalInventoryIsBelowMinimumGoalShouldThrowArgumentException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id
        });

        var repository = CreateRepository(context);
        var request = BuildValidSaveBatchRequest(product.Id, deliveryPoint.Id);
        request.MinimumGoal = 50;
        request.Packages[0].AvailableQuantity = 5;

        // Raises ;THROW 50223
        await Assert.ThrowsAsync<ArgumentException>(
            () => repository.UpdateBatchAsync(batch.Id, producer.Id, request));
    }

    [Fact]
    public async Task TestUpdateBatchWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var request = BuildValidSaveBatchRequest(baseProductId: 1, deliveryPointId: 1);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.UpdateBatchAsync(batchId: 1, producerId: 1, request, cts.Token));
    }

    #endregion
    
    #region CancelBatchAsync

    [Fact]
    public async Task TestCancelBatchWhenBatchIsActiveAndHasNoPaidOrdersShouldSetStatusCancelled()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            Status = "Active"
        });
        var repository = CreateRepository(context);

        await repository.CancelBatchAsync(batch.Id, producer.Id);

        await using var assertContext = fixture.CreateDbContext();
        var updatedBatch = await assertContext.Batches.FindAsync(batch.Id);
        Assert.NotNull(updatedBatch);
        Assert.Equal("Cancelled", updatedBatch.Status);
    }

    [Fact]
    public async Task TestCancelBatchWhenBatchDoesNotBelongToProducerShouldThrowKeyNotFoundException()
    {
        await using var context = fixture.CreateDbContext();
        var owner = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var otherProducer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, owner.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = owner.Id,
            DeliveryPointId = deliveryPoint.Id,
            Status = "Active"
        });
        var repository = CreateRepository(context);

        // Raises ;THROW 50216
        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => repository.CancelBatchAsync(batch.Id, otherProducer.Id));
    }

    [Fact]
    public async Task TestCancelBatchWhenBatchIsNotActiveShouldThrowInvalidOperationException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId =  product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            Status = "Cancelled"
        });
        var repository = CreateRepository(context);

        // Raises ;THROW 50217
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.CancelBatchAsync(batch.Id, producer.Id));
    }

    [Fact]
    public async Task TestCancelBatchWhenBatchHasPaidOrderShouldThrowInvalidOperationException()
    {
        await using var context = fixture.CreateDbContext();
        var producer = await SeedUserAsync(context, roleId: 2, isVerified: true);
        var buyer = await SeedUserAsync(context, roleId: 1, isVerified: true);
        var category = await SeedCategoryAsync(context);
        var product = await SeedBaseProductAsync(context, producer.Id, category.Id);
        var deliveryPoint = await SeedDeliveryPointAsync(context);
        var batch = await SeedBatchAsync(new BatchSeedArguments
        {
            Context = context,
            BaseProductId = product.Id,
            ProducerId = producer.Id,
            DeliveryPointId = deliveryPoint.Id,
            Status = "Active"
        });
        await SeedOrderAsync(context, buyer.Id, batch.Id, paymentStatus: "Paid");
        var repository = CreateRepository(context);

        // Raises ;THROW 50218
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.CancelBatchAsync(batch.Id, producer.Id));
    }

    [Fact]
    public async Task TestCancelBatchWhenCancellationRequestedShouldThrowOperationCanceledException()
    {
        await using var context = fixture.CreateDbContext();
        var repository = CreateRepository(context);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => repository.CancelBatchAsync(batchId: 1, producerId: 1, cts.Token));
    }

    #endregion

    #region Helpers

    private static BatchRepository CreateRepository(TequioDbContext context) =>
        new(context, NullLogger<BatchRepository>.Instance);

    private TequioDbContext CreateBrokenContext()
    {
        var brokenConnectionString = fixture.ConnectionString + ";Initial Catalog=NonExistentDb_Test";
        var options = new DbContextOptionsBuilder<TequioDbContext>()
            .UseSqlServer(brokenConnectionString)
            .Options;

        return new TequioDbContext(options);
    }

    internal static async Task<User> SeedUserAsync(
        TequioDbContext context,
        int roleId,
        bool isVerified,
        string? locality = "Xalapa")
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];

        var user = new User
        {
            RoleId = roleId,
            Email = $"batch_{uniqueId}@tequio.com",
            PasswordHash = "hashed_password_placeholder",
            FirstName = "Productor",
            PaternalLastName = "Lote",
            BirthDate = new DateOnly(1992, 5, 10),
            Locality = locality,
            IsVerified = isVerified,
            RegistrationDate = DateTime.UtcNow
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static async Task<ProductCategory> SeedCategoryAsync(TequioDbContext context)
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];

        var category = new ProductCategory
        {
            Name = $"CatLote_{uniqueId}"
        };

        context.ProductCategories.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    private static async Task<BaseProduct> SeedBaseProductAsync(
        TequioDbContext context,
        int producerId,
        int categoryId,
        string? imageUrl = "https://cdn.tequio.com/default.jpg")
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];

        var product = new BaseProduct
        {
            ProducerId = producerId,
            CategoryId = categoryId,
            Name = $"Producto_{uniqueId}",
            ShortDescription = "Descripción corta de prueba",
            ImageUrl = imageUrl,
            MeasurementUnit = "kg",
            IsActive = true
        };

        context.BaseProducts.Add(product);
        await context.SaveChangesAsync();
        return product;
    }

    private static async Task<DeliveryPoint> SeedDeliveryPointAsync(
        TequioDbContext context,
        string? references = "Referencia de prueba")
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];

        var deliveryPoint = new DeliveryPoint
        {
            Name = $"Punto_{uniqueId}",
            Street = "Calle Principal",
            Number = "100",
            City = "Xalapa",
            MunicipalityId = 1,
            ZipCode = "91000",
            Neighborhood = "Centro",
            References = references,
            BusinessHours = "09:00-18:00",
            Latitude = 19.54377000m,
            Longitude = -96.91018000m,
            IsActive = true
        };

        context.DeliveryPoints.Add(deliveryPoint);
        await context.SaveChangesAsync();
        return deliveryPoint;
    }

    private class BatchSeedArguments
    {
        public required TequioDbContext Context { get; init; }
        public required int BaseProductId { get; init; }
        public required int ProducerId { get; init; }
        public required int DeliveryPointId { get; init; }
        public string? BatchName { get; init; }
        public DateTime? Deadline { get; init; }
        public string Status { get; init; } = "Active";
        public DateTime? PublicationDate { get; init; }
    }

    private static async Task<Batch> SeedBatchAsync(BatchSeedArguments arguments)
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];

        var batch = new Batch
        {
            BaseProductId = arguments.BaseProductId,
            ProducerId = arguments.ProducerId,
            DeliveryPointId = arguments.DeliveryPointId,
            BatchName = arguments.BatchName ?? $"Lote_{uniqueId}",
            Description = "Descripción del lote de prueba",
            MinimumGoal = 10,
            Deadline = arguments.Deadline ?? DateTime.UtcNow.AddDays(7),
            Status = arguments.Status,
            PublicationDate = arguments.PublicationDate ?? DateTime.UtcNow
        };

        arguments.Context.Batches.Add(batch);
        await arguments.Context.SaveChangesAsync();
        return batch;
    }

    private static async Task<Package> SeedPackageAsync(
        TequioDbContext context,
        int batchId,
        decimal price,
        int availableQuantity)
    {
        var uniqueId = Guid.NewGuid().ToString("N")[..8];

        var package = new Package
        {
            BatchId = batchId,
            PackageName = $"Paquete_{uniqueId}",
            Content = "Contenido de prueba",
            Price = price,
            AvailableQuantity = availableQuantity
        };

        context.Packages.Add(package);
        await context.SaveChangesAsync();
        return package;
    }

    private static async Task SeedOrderAsync(
        TequioDbContext context,
        int buyerId,
        int batchId,
        string paymentStatus)
    {
        var order = new Order
        {
            BuyerId = buyerId,
            BatchId = batchId,
            TransactionDate = DateTime.UtcNow,
            TotalPaid = 150.00m,
            PaymentStatus = paymentStatus,
            DeliveryStatus = "Pending"
        };

        context.Orders.Add(order);
        await context.SaveChangesAsync();
    }
    
    private static SaveBatchRequestDto BuildValidSaveBatchRequest(
        int baseProductId,
        int deliveryPointId,
        int? packageId = null)
    {
        return new SaveBatchRequestDto
        {
            BaseProductId = baseProductId,
            DeliveryPointId = deliveryPointId,
            BatchName = "Lote Editado",
            Description = "Descripción actualizada",
            MinimumGoal = 5,
            Deadline = DateTime.UtcNow.AddDays(7),
            Packages =
            [
                new SaveBatchPackageDto
                {
                    PackageId = packageId,
                    PackageName = "Paquete Principal",
                    Content = "Contenido estándar",
                    Price = 100.00m,
                    AvailableQuantity = 10
                }
            ]
        };
    }

    private sealed class OrderWithDetailSeedArguments
    {
        public required TequioDbContext Context { get; init; }
        public required int BuyerId { get; init; }
        public required int BatchId { get; init; }
        public required int PackageId { get; init; }
        public required int Quantity { get; init; }
        public required decimal UnitPrice { get; init; }
        public required string PaymentStatus { get; init; }
    }

    private static async Task SeedOrderWithDetailAsync(OrderWithDetailSeedArguments arguments)
    {
        var order = new Order
        {
            BuyerId = arguments.BuyerId,
            BatchId = arguments.BatchId,
            TransactionDate = DateTime.UtcNow,
            TotalPaid = arguments.Quantity * arguments.UnitPrice,
            PaymentStatus = arguments.PaymentStatus,
            DeliveryStatus = "Pending"
        };

        arguments.Context.Orders.Add(order);
        await arguments.Context.SaveChangesAsync();

        var detail = new OrderDetail
        {
            OrderId = order.Id,
            PackageId = arguments.PackageId,
            Quantity = arguments.Quantity,
            UnitPrice = arguments.UnitPrice
        };

        arguments.Context.OrderDetails.Add(detail);
        await arguments.Context.SaveChangesAsync();
    }

    #endregion
}
