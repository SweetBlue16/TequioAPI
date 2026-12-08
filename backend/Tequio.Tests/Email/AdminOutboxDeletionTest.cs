using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Tequio.Api.Workers;
using Tequio.Domain.Email;
using Tequio.Infrastructure.Models;
using Tequio.Infrastructure.Repositories;
using Tequio.Tests.Http;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Email;

public sealed class AdminOutboxDeletionTest(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    [Fact]
    public async Task TestDeleteAdminWithOtpJobsShouldScrubJobsAndPreserveOtherAccounts()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await BatchRepositoryTest.SeedUserAsync(db, 3, true);
        var master = await BatchRepositoryTest.SeedUserAsync(db, 4, true);
        string[] states = ["Pending", "Sending", "Delivered", "Expired", "Failed"];
        foreach (string state in states)
        {
            await SeedJobAsync(db, admin.Id, state);
        }
        await SeedJobAsync(db, master.Id, "Pending");

        var denied = await Assert.ThrowsAsync<SqlException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.USP_DeleteAdmin {master.Id}"));
        Assert.Equal(50025, denied.Number);
        await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.USP_DeleteAdmin {admin.Id}");

        Assert.False(await db.Users.AsNoTracking().AnyAsync(user => user.Id == admin.Id));
        Assert.Equal(0, await db.Database.SqlQuery<int>(
            $"SELECT COUNT(*) AS Value FROM dbo.VerificationCode WHERE UserId={admin.Id}").SingleAsync());
        foreach (string state in states)
        {
            string key = $"{admin.Id}-{state}";
            string expected = state is "Pending" or "Sending" ? "Expired" : state;
            Assert.Equal(expected, await db.Database.SqlQuery<string>($"""
                SELECT State AS Value FROM dbo.EmailOutbox
                WHERE JobKey={key} AND CodeId IS NULL AND Payload IS NULL AND Claim IS NULL AND Attempts=1
                """).SingleAsync());
        }
        Assert.Equal(1, await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value FROM dbo.EmailOutbox AS job
            JOIN dbo.VerificationCode AS code ON code.Id=job.CodeId
            WHERE code.UserId={master.Id} AND job.State='Pending' AND job.Payload='fixture' AND job.Attempts=1
            """).SingleAsync());
    }

    private static Task SeedJobAsync(TequioDbContext db, int userId, string state)
    {
        string key = $"{userId}-{state}";
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT dbo.VerificationCode(UserId, Code, Type, ExpirationDate)
            VALUES ({userId}, '123456', 'PasswordRecovery', DATEADD(MINUTE, 10, GETDATE()));
            INSERT dbo.EmailOutbox(JobKey, Payload, CodeId, State, Claim, Attempts, AvailableAt)
            VALUES ({key}, 'fixture', SCOPE_IDENTITY(), {state},
                CASE WHEN {state}='Sending' THEN NEWID() END, 1, DATEADD(DAY, 1, SYSUTCDATETIME()));
            """);
    }

    [Fact]
    public async Task TestDeleteAdminWithTransportInFlightShouldPreventRetryAfterFailure()
    {
        await using var db = fixture.CreateDbContext();
        var admin = await BatchRepositoryTest.SeedUserAsync(db, 3, true);
        var protection = new EphemeralDataProtectionProvider();
        var type = SecurityCodeEmailType.PasswordRecovery;
        await new VerificationCodeRepository(db).SaveAsync(admin.Id, "123456", type);
        await new EmailOutbox(db, protection).SendSecurityCodeAsync(new SecurityCodeEmailRequest
        {
            UserId = admin.Id, RecipientEmail = admin.Email, Type = type, VerificationCode = "123456"
        });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new Mock<IEmailService>(MockBehavior.Strict);
        transport.Setup(mail => mail.SendSecurityCodeAsync(It.IsAny<SecurityCodeEmailRequest>(),
            It.IsAny<CancellationToken>())).Returns(async () =>
            {
                started.SetResult();
                await finish.Task;
                throw new IOException("Simulated SMTP failure");
            });
        await using var workerDb = fixture.CreateDbContext();
        var dispatcher = new EmailDispatcher(workerDb, protection, transport.Object, NullLogger<EmailDispatcher>.Instance);
        var dispatch = dispatcher.DispatchAsync(CancellationToken.None);
        try
        {
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.USP_DeleteAdmin {admin.Id}");
        }
        finally
        {
            finish.TrySetResult();
        }

        Assert.True(await dispatch);
        Assert.False(await dispatcher.DispatchAsync(CancellationToken.None));
        transport.Verify(mail => mail.SendSecurityCodeAsync(It.IsAny<SecurityCodeEmailRequest>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TestRestartWithExistingKeyRingShouldDecryptPriorOutboxPayload()
    {
        string message = Guid.NewGuid().ToString();
        string encrypted;
        await using (var firstRoot = new WebApplicationFactory<Program>())
        await using (var first = new HostPolicyTest(fixture).Configure(firstRoot, true))
        {
            encrypted = first.Services.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector("Tequio.EmailOutbox.v1").Protect(message);
        }

        await using var secondRoot = new WebApplicationFactory<Program>();
        await using var second = new HostPolicyTest(fixture).Configure(secondRoot, true);
        var protector = second.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("Tequio.EmailOutbox.v1");

        Assert.Equal(message, protector.Unprotect(encrypted));
    }
}
