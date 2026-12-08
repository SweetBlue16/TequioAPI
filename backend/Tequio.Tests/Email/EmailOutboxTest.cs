using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Tequio.Tests.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Tequio.Api.Workers;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Infrastructure.Repositories;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Email;

public sealed class EmailOutboxTest(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task TestRecoverWithBlockedMailTransportShouldReturnBeforeSmtpCompletes()
    {
        await using var database = fixture.CreateDbContext();
        var buyer = await BatchRepositoryTest.SeedUserAsync(database, 1, true);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var smtp = new Mock<IEmailService>(MockBehavior.Strict);
        smtp.Setup(sender => sender.SendSecurityCodeAsync(
            It.Is<SecurityCodeEmailRequest>(request => request.RecipientEmail == buyer.Email),
            It.IsAny<CancellationToken>())).Returns(async () =>
            {
                started.TrySetResult();
                await release.Task;
            });
        await using var root = new WebApplicationFactory<Program>();
        await using var configured = new HostPolicyTest(fixture).Configure(root, true);
        await using var application = configured.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddScoped<IEmailService, EmailOutbox>();
            services.AddKeyedSingleton<IEmailService>("smtp", smtp.Object);
        }));
        using var client = application.CreateClient();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));

        try
        {
            var request = client.PostAsJsonAsync("/api/v1/auth/recover", new { buyer.Email }, deadline.Token);
            await started.Task.WaitAsync(deadline.Token);
            using var response = await request.WaitAsync(deadline.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(release.Task.IsCompleted);
            Assert.Equal("Sending", await database.Database.SqlQuery<string>(
                $"SELECT e.State AS Value FROM dbo.EmailOutbox e JOIN dbo.VerificationCode v ON v.Id=e.CodeId WHERE v.UserId={buyer.Id}").SingleAsync(deadline.Token));
        }
        finally
        {
            release.TrySetResult();
        }
    }

    [Fact]
    public async Task TestDispatchWithUnavailableTransportShouldPersistRetryAndDeliverAfterRestart()
    {
        var protection = new EphemeralDataProtectionProvider();
        var receipt = new OrderReceiptEmailDto { OrderFolio = Guid.NewGuid().ToString("N"), BuyerEmail = "buyer@example.invalid" };
        string key = "receipt-" + receipt.OrderFolio;
        await using (var database = fixture.CreateDbContext())
        {
            var queue = new EmailOutbox(database, protection);
            await queue.SendOrderReceiptEmailAsync(receipt);
            await queue.SendOrderReceiptEmailAsync(receipt);
            string payload = await database.Database.SqlQuery<string>(
                $"SELECT Payload AS Value FROM dbo.EmailOutbox WHERE JobKey={key}").SingleAsync();
            Assert.DoesNotContain(receipt.BuyerEmail, payload);
        }

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new Mock<IEmailService>(MockBehavior.Strict);
        transport.Setup(service => service.SendOrderReceiptEmailAsync(
            It.Is<OrderReceiptEmailDto>(item => item.OrderFolio == receipt.OrderFolio), It.IsAny<CancellationToken>()))
            .Returns(async () => { entered.SetResult(); await release.Task; throw new IOException("Offline"); });
        await using (var first = fixture.CreateDbContext())
        {
            var worker = new EmailDispatcher(first, protection, transport.Object, NullLogger<EmailDispatcher>.Instance);
            var sending = worker.DispatchAsync(CancellationToken.None);
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.False(sending.IsCompleted);
            }
            finally
            {
                release.TrySetResult();
            }
            Assert.True(await sending);
            Assert.Equal("Pending", await first.Database.SqlQuery<string>(
                $"SELECT State AS Value FROM dbo.EmailOutbox WHERE JobKey={key} AND Attempts=1 AND AvailableAt>SYSUTCDATETIME()").SingleAsync());
        }

        await using var next = fixture.CreateDbContext();
        await next.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.EmailOutbox SET AvailableAt=SYSUTCDATETIME() WHERE JobKey={key}");
        transport.Setup(service => service.SendOrderReceiptEmailAsync(It.IsAny<OrderReceiptEmailDto>(),
            It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var restarted = new EmailDispatcher(next, protection, transport.Object, NullLogger<EmailDispatcher>.Instance);
        Assert.True(await restarted.DispatchAsync(CancellationToken.None));
        Assert.Equal("Delivered", await next.Database.SqlQuery<string>(
            $"SELECT State AS Value FROM dbo.EmailOutbox WHERE JobKey={key} AND Attempts=2 AND Payload IS NULL").SingleAsync());
    }

    [Fact]
    public async Task TestDispatchWithReplacedCodeShouldDiscardObsoleteNotification()
    {
        await using var db = fixture.CreateDbContext();
        var buyer = await BatchRepositoryTest.SeedUserAsync(db, 1, false);
        var codes = new VerificationCodeRepository(db);
        var protection = new EphemeralDataProtectionProvider();
        var queue = new EmailOutbox(db, protection);
        var purpose = SecurityCodeEmailType.AccountVerification;
        await codes.SaveAsync(buyer.Id, "123456", purpose);
        await queue.SendSecurityCodeAsync(new SecurityCodeEmailRequest
        {
            UserId = buyer.Id, RecipientEmail = buyer.Email, Type = purpose, VerificationCode = "123456"
        });
        await codes.SaveAsync(buyer.Id, "654321", purpose);
        var transport = new Mock<IEmailService>(MockBehavior.Strict);
        var worker = new EmailDispatcher(db, protection, transport.Object, NullLogger<EmailDispatcher>.Instance);

        Assert.True(await worker.DispatchAsync(CancellationToken.None));
        transport.VerifyNoOtherCalls();
        Assert.Equal("Expired", await db.Database.SqlQuery<string>(
            $"SELECT e.State AS Value FROM dbo.EmailOutbox e JOIN dbo.VerificationCode v ON v.Id=e.CodeId WHERE v.UserId={buyer.Id}").SingleAsync());
    }
}
