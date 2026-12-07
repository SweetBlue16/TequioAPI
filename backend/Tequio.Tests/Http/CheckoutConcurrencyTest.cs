using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Domain.Services;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Http;

/// <summary>CP-COM-04 checks the real checkout transaction with independent authenticated buyers.</summary>
[Collection("DatabaseCollection")]
public class CheckoutConcurrencyTest(DatabaseFixture fixture, Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public async Task TestCheckoutWithFiftyBuyersAndTenPackagesShouldCreateExactlyTenReservations()
    {
        await RunCheckoutAsync(10, separateBatches: false);
    }

    [Fact]
    public async Task TestCheckoutWithSufficientStockAcrossTwoBatchesShouldPreserveBothInventories()
    {
        await RunCheckoutAsync(30, separateBatches: true);
    }

    private async Task RunCheckoutAsync(int stock, bool separateBatches)
    {
        await using var context = fixture.CreateDbContext();
        var (first, batch, package) = await BatchRepositoryTest.SeedCheckoutAsync(context, 7, stock);
        var other = separateBatches
            ? await BatchRepositoryTest.SeedCheckoutAsync(context, 7, stock)
            : (first, batch, package);
        var buyers = new List<int> { first.Id };
        while (buyers.Count < 50)
        {
            var buyer = await BatchRepositoryTest.SeedUserAsync(context, roleId: 1, isVerified: true);
            buyers.Add(buyer.Id);
        }

        var payments = new Mock<IStripePaymentService>();
        payments.Setup(gateway => gateway.CreatePaymentIntentAsync(
                package.Price, "mxn", It.IsAny<IDictionary<string, string>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new PaymentIntentResultDto
            {
                PaymentIntentId = Guid.NewGuid().ToString("N"), ClientSecret = "test-only", Status = "requires_payment_method"
            });
        var key = new JwtSigningKey(RandomNumberGenerator.GetBytes(32));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:TequioDatabase"] = fixture.ConnectionString,
            ["Jwt:Issuer"] = "CheckoutTest", ["Jwt:Audience"] = "CheckoutClients",
            ["MasterAdmin:Email"] = "checkout-seed@example.invalid",
            ["MasterAdmin:Password"] = Guid.NewGuid().ToString("N")
        }).Build();
        await using var root = new WebApplicationFactory<Program>();
        await using var host = root.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, settings) => settings.AddConfiguration(configuration));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(key);
                services.AddSingleton(payments.Object);
                services.AddSingleton(Mock.Of<IEmailService>());
            });
        });
        using var client = host.CreateClient();
        var tokens = new JwtProvider(configuration, key);
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = buyers.Select(async (buyer, index) =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/orders");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
                tokens.GenerateToken(buyer.ToString(CultureInfo.InvariantCulture), "1"));
            var (_, target, item) = index % 2 == 0 ? (first, batch, package) : other;
            request.Content = JsonContent.Create(new { batchId = target.Id, packages = new[] { new { packageId = item.Id, quantity = 1 } } });
            await start.Task;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            using var response = await client.SendAsync(request);
            return (Buyer: buyer, Batch: target.Id, response.StatusCode, Ms: clock.Elapsed.TotalMilliseconds);
        }).ToArray();

        start.SetResult();
        var outcomes = await Task.WhenAll(requests);

        int expected = separateBatches ? 50 : stock;
        Assert.Equal(expected, outcomes.Count(row => row.StatusCode == HttpStatusCode.Created));
        Assert.Equal(50 - expected, outcomes.Count(row => row.StatusCode == HttpStatusCode.Conflict));
        foreach (var (_, target, item) in new[] { (first, batch, package), other }.Distinct())
        {
            var accepted = outcomes.Where(row => row.Batch == target.Id && row.StatusCode == HttpStatusCode.Created)
                .Select(row => row.Buyer).Order().ToList();
            await context.Entry(item).ReloadAsync();
            Assert.Equal(stock - accepted.Count, item.AvailableQuantity);
            var owners = await context.Orders.Where(row => row.BatchId == target.Id)
                .OrderBy(row => row.BuyerId).Select(row => row.BuyerId).ToListAsync();
            Assert.Equal(accepted, owners);
            Assert.Equal(accepted.Count, await context.OrderDetails.Where(row => row.PackageId == item.Id).SumAsync(row => row.Quantity));
        }
        double p95 = outcomes.Select(row => row.Ms).Order().ElementAt(47);
        output.WriteLine(FormattableString.Invariant($"Checkout accepted={expected}/50 p95={p95:F2} ms"));
        payments.Verify(gateway => gateway.CreatePaymentIntentAsync(
            package.Price, "mxn", It.IsAny<IDictionary<string, string>?>(), It.IsAny<CancellationToken>()), Times.Exactly(expected));
    }
}
