using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Http;

[Collection("DatabaseCollection")]
public class OrderLifecycleTest(DatabaseFixture fixture)
{
    private const string Orders = "/api/v1/orders";

    [Fact]
    public async Task TestCheckoutWithConfirmedPaymentShouldUpdateMetricsAndDeliverOnce()
    {
        await using var db = fixture.CreateDbContext();
        var (buyer, batch, package) = await BatchRepositoryTest.SeedCheckoutAsync(db, 7, 5);
        var stranger = await BatchRepositoryTest.SeedUserAsync(db, 2, true);
        batch.MinimumGoal = 2;
        await db.SaveChangesAsync();
        string intent = Guid.NewGuid().ToString("N");
        var gateway = new Mock<IStripePaymentService>(MockBehavior.Strict);
        gateway.Setup(service => service.CreatePaymentIntentAsync(20m, "mxn",
            It.IsAny<IDictionary<string, string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PaymentIntentResultDto
            {
                PaymentIntentId = intent, ClientSecret = "fixture", Status = "requires_payment_method"
            });

        await using var root = new WebApplicationFactory<Program>();
        await using var configured = new HostPolicyTest(fixture).Configure(root, true);
        await using var host = configured.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services => services.AddSingleton(gateway.Object)));
        using var client = host.CreateClient();
        using var scope = host.Services.CreateScope();
        var jwt = scope.ServiceProvider.GetRequiredService<IJwtProvider>();
        void SignIn(int user, string role) =>
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", jwt.GenerateToken(user.ToString(CultureInfo.InvariantCulture), role));

        var checkout = new { batchId = batch.Id, packages = new[] { new { packageId = package.Id, quantity = 2 } } };
        SignIn(batch.ProducerId, "2");
        var manifestPath = $"/api/v1/reports/manifest/{batch.Id}";
        using (var empty = new XLWorkbook(new MemoryStream(await client.GetByteArrayAsync(manifestPath))))
        {
            Assert.Contains(empty.Worksheet(1).CellsUsed(), cell =>
                cell.GetFormattedString() == "No hay órdenes registradas para este lote.");
        }
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Orders, checkout)).StatusCode);
        SignIn(buyer.Id, "1");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/metrics/admin")).StatusCode);
        using var created = await client.PostAsJsonAsync(Orders, checkout);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receipt = (await created.Content.ReadFromJsonAsync<CreateOrderResponseDto>())!;
        var confirmation = new PaymentConfirmationResultDto
        {
            PaymentIntentId = intent, BuyerId = buyer.Id.ToString(CultureInfo.InvariantCulture),
            OrderId = receipt.OrderId.ToString(CultureInfo.InvariantCulture)
        };
        gateway.Setup(service => service.ConfirmPaymentStatusAsync(intent, It.IsAny<CancellationToken>()))
            .ReturnsAsync(confirmation);
        string confirm = $"{Orders}/{receipt.OrderId}/confirm-payment";
        var reference = new { paymentIntentId = intent };
        Assert.Equal(HttpStatusCode.PaymentRequired, (await client.PatchAsJsonAsync(confirm, reference)).StatusCode);
        gateway.Setup(service => service.ConfirmPaymentStatusAsync("missing", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PaymentProcessingException("Pago inexistente"));
        Assert.Equal(HttpStatusCode.BadGateway, (await client.PatchAsJsonAsync(confirm, new { paymentIntentId = "missing" })).StatusCode);
        Assert.NotEqual("Paid", (await db.Orders.AsNoTracking().SingleAsync(row => row.Id == receipt.OrderId)).PaymentStatus);
        confirmation.IsSucceeded = true;
        SignIn(stranger.Id, "2");
        Assert.Equal(HttpStatusCode.PaymentRequired, (await client.PatchAsJsonAsync(confirm, reference)).StatusCode);
        SignIn(buyer.Id, "1");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(confirm, reference)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsJsonAsync(confirm, reference)).StatusCode);

        var (_, secondBatch, secondPackage) = await BatchRepositoryTest.SeedCheckoutAsync(db, 7, 4);
        var repository = new Tequio.Infrastructure.Repositories.OrderRepository(db,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Tequio.Infrastructure.Repositories.OrderRepository>.Instance);
        var second = await repository.CreateOrderAtomicAsync(buyer.Id, new CreateOrderRequestDto
        {
            BatchId = secondBatch.Id, Packages = [new() { PackageId = secondPackage.Id, Quantity = 1 }]
        });
        string secondConfirm = $"{Orders}/{second.OrderId}/confirm-payment";
        Assert.Equal(HttpStatusCode.PaymentRequired, (await client.PatchAsJsonAsync(secondConfirm, reference)).StatusCode);
        Assert.NotEqual("Paid", (await db.Orders.SingleAsync(row => row.Id == second.OrderId)).PaymentStatus);
        Assert.Equal(0, await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM dbo.Payment WHERE OrderId={second.OrderId} AND PaymentIntentId={intent}").SingleAsync());
        await db.Entry(secondPackage).ReloadAsync();
        Assert.Equal(3, secondPackage.AvailableQuantity);
        const string declinedIntent = "pi_declined_fixture";
        var decline = new PaymentConfirmationResultDto
        {
            OrderId = second.OrderId.ToString(CultureInfo.InvariantCulture),
            BuyerId = buyer.Id.ToString(CultureInfo.InvariantCulture),
            PaymentIntentId = declinedIntent, Status = "requires_payment_method", HasCardDecline = true
        };
        gateway.Setup(service => service.ConfirmPaymentStatusAsync(declinedIntent, It.IsAny<CancellationToken>()))
            .ReturnsAsync(decline);
        gateway.Setup(service => service.CancelDeclinedIntentAsync(declinedIntent, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var failedReference = new { paymentIntentId = declinedIntent };
        Assert.Equal(HttpStatusCode.Gone, (await client.PatchAsJsonAsync(secondConfirm, failedReference)).StatusCode);
        decline.Status = "canceled";
        Assert.Equal(HttpStatusCode.Gone, (await client.PatchAsJsonAsync(secondConfirm, failedReference)).StatusCode);
        await db.Entry(secondPackage).ReloadAsync();
        Assert.Equal(4, secondPackage.AvailableQuantity);
        Assert.Equal("Failed", (await db.Orders.AsNoTracking().SingleAsync(row => row.Id == second.OrderId)).PaymentStatus);
        gateway.Verify(service => service.CancelDeclinedIntentAsync(declinedIntent, It.IsAny<CancellationToken>()), Times.Once);

        gateway.Verify(service => service.CreatePaymentIntentAsync(20m, "mxn",
            It.IsAny<IDictionary<string, string>?>(), It.IsAny<CancellationToken>()), Times.Once);

        await db.Entry(package).ReloadAsync();
        Assert.Equal(3, package.AvailableQuantity);
        Assert.Single(await db.Orders.Where(row => row.BatchId == batch.Id).ToListAsync());
        Assert.Equal(1, await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM dbo.Payment WHERE OrderId={receipt.OrderId} AND PaymentIntentId={intent}").SingleAsync());
        var progress = await client.GetFromJsonAsync<BatchDetailResponseDto>($"/api/v1/batches/{batch.Id}");
        Assert.Equal(100m, progress!.GoalPercentage);
        string receiptPath = $"/api/v1/reports/receipts/{receipt.OrderId}";
        SignIn(buyer.Id, "1");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(receiptPath)).StatusCode);
        batch.Status = "Confirmed";
        await db.SaveChangesAsync();

        string secondReceipt = $"/api/v1/reports/receipts/{second.OrderId}";
        secondBatch.Status = "Confirmed";
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(secondReceipt)).StatusCode);
        batch.Status = "Cancelled";
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(receiptPath)).StatusCode);
        batch.Status = "Confirmed";
        await db.SaveChangesAsync();
        using var purchasePdf = await client.GetAsync(receiptPath);
        purchasePdf.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", purchasePdf.Content.Headers.ContentType!.MediaType);
        Assert.Contains($"comprobante-{receipt.OrderId}.pdf", purchasePdf.Content.Headers.ContentDisposition!.ToString());
        Assert.True((await purchasePdf.Content.ReadAsByteArrayAsync()).AsSpan().StartsWith("%PDF-"u8));
        SignIn(stranger.Id, "2");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(receiptPath)).StatusCode);

        var code = new { receipt.DeliveryCode, batchId = batch.Id };
        string history = $"{Orders}/batch/{batch.Id}/deliveries";
        string manifest = $"/api/v1/reports/manifest/{batch.Id}";
        SignIn(stranger.Id, "2");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(history)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(manifest)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Orders + "/preview-delivery", code)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Orders + "/validate-delivery", code)).StatusCode);

        SignIn(batch.ProducerId, "2");
        using var preview = await client.PostAsJsonAsync(Orders + "/preview-delivery", code);
        preview.EnsureSuccessStatusCode();
        var summary = (await preview.Content.ReadFromJsonAsync<PreviewDeliveryResponseDto>())!;
        Assert.Equal(buyer.Id, summary.BuyerId);
        Assert.Equal(2, Assert.Single(summary.Packages).Quantity);
        Assert.Empty((await client.GetFromJsonAsync<BatchDeliveriesResponseDto>(history))!.Items);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(Orders + "/validate-delivery", code)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(Orders + "/validate-delivery", code)).StatusCode);
        var delivered = (await client.GetFromJsonAsync<BatchDeliveriesResponseDto>(history))!;
        Assert.Equal(1, delivered.DeliveredOrders);
        Assert.Equal(receipt.OrderId, Assert.Single(delivered.Items).OrderId);
        Assert.Equal(2, Assert.Single(delivered.Items[0].Packages).Quantity);

        var own = (await client.GetFromJsonAsync<ProducerDashboardResponseDto>("/api/v1/metrics/producer"))!;
        Assert.Equal(batch.ProducerId, own.ProducerId);
        Assert.Equal(20m, own.Summary.ConfirmedRevenue);
        Assert.Equal(2, own.Summary.SoldPackageCount);
        using var workbook = new XLWorkbook(new MemoryStream(await client.GetByteArrayAsync(manifest)));
        var cells = workbook.Worksheet(1).CellsUsed().Select(cell => cell.GetFormattedString()).ToList();
        Assert.Contains("Folio", cells);
        Assert.Contains("Comprador", cells);
        Assert.Contains("Cantidad", cells);
        Assert.Contains(buyer.Email, cells);
        Assert.Contains(summary.BuyerFullName, cells);
        Assert.Contains($"{summary.Packages[0].PackageName} ({package.Content})", cells);
        Assert.Contains(cells, text => text.Contains(progress.DeliveryPointName, StringComparison.Ordinal));
        Assert.Contains("2", cells);
        var pdf = await client.GetByteArrayAsync("/api/v1/reports/sales");
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));

        SignIn(1, "4");
        var global = (await client.GetFromJsonAsync<AdminDashboardResponseDto>("/api/v1/metrics/admin"))!;
        Assert.True(global.Summary.DeliveredOrderCount >= 1);
        Assert.NotEmpty(global.UsersByRole);
        Assert.Contains(global.Breakdown, row => row.CategoryId == progress.CategoryId && row.DeliveredOrderCount >= 1);
    }
}
