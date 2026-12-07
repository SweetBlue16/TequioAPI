using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Domain.Services;
using Tequio.Domain.VerificationCodes;
using Tequio.Infrastructure.Repositories;
using Xunit;

namespace Tequio.Tests.Repositories;

[Collection("DatabaseCollection")]
public class AccountLifecycleTest(DatabaseFixture fixture)
{
    private const string Code = "073164";

    private static RegisterRequestDto Account(int role) => new()
    {
        Email = $"{Guid.NewGuid():N}@example.test", RoleId = role,
        FirstName = "Ana", PaternalLastName = "Ruiz", Password = "Initial9!",
        BirthDate = new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Utc)
    };

    private static AuthService Service(AuthRepository users, VerificationCodeRepository codes)
    {
        var logger = Mock.Of<ILogger<AuthService>>(log => log.IsEnabled(LogLevel.Information));
        var generator = Mock.Of<IVerificationCodeGenerator>(source => source.GenerateCode() == Code);
        return new AuthService(users, Mock.Of<IJwtProvider>(), generator, codes, Mock.Of<IEmailService>(), logger);
    }

    [Fact]
    public async Task TestRegisterWithEighteenthBirthdayShouldAllowTodayButRejectTomorrow()
    {
        await using var context = fixture.CreateDbContext();
        var users = new AuthRepository(context);
        var request = Account(2);
        var today = await context.Database.SqlQuery<DateTime>($"SELECT GETDATE() AS Value").SingleAsync();
        request.BirthDate = today.Date.AddYears(-18).AddDays(1);
        await Assert.ThrowsAsync<ArgumentException>(() => users.CreateUserAsync(request, "unused"));
        request.BirthDate = today.Date.AddYears(-18);

        int id = await users.CreateUserAsync(request, "unused");

        Assert.Equal(2, (await context.Users.FindAsync(id))!.RoleId);
    }

    [Fact]
    public async Task TestResetWithVerifiedAccountShouldRejectInvalidCodeAndConsumeSuccessfulCode()
    {
        await using var context = fixture.CreateDbContext();
        var users = new AuthRepository(context);
        var service = Service(users, new VerificationCodeRepository(context));
        var request = Account(1);
        var reset = new ResetPasswordRequestDto { Email = request.Email, Code = "111111", NewPassword = "Replacement8!" };
        await Assert.ThrowsAsync<ArgumentException>(() => service.ResetPasswordAsync(reset));
        int id = await service.RegisterUserAsync(request);
        await service.VerifyAccountAsync(new VerifyAccountRequestDto { Email = request.Email, VerificationCode = Code });
        await service.SendPasswordRecoveryCodeAsync(request.Email);

        await Assert.ThrowsAsync<ArgumentException>(() => service.ResetPasswordAsync(reset));
        var user = await context.Users.FindAsync(id);
        Assert.NotNull(user);
        Assert.True(BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash));
        reset.Code = Code;
        await service.ResetPasswordAsync(reset);
        await context.Entry(user).ReloadAsync();

        Assert.True(BCrypt.Net.BCrypt.Verify(reset.NewPassword, user.PasswordHash));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ResetPasswordAsync(reset));
        var login = new LoginRequestDto { Email = request.Email, Password = request.Password };
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.AuthenticateUserAsync(login));
    }

    [Fact]
    public async Task TestAdminDirectoryWithPendingAuthorizationShouldListActivateAndDeleteOnlyAdmins()
    {
        await using var context = fixture.CreateDbContext();
        var users = new AuthRepository(context);
        var service = Service(users, new VerificationCodeRepository(context));
        var request = Account(3);
        var authorization = new AuthorizeAdminRequestDto { NewAdminEmail = request.Email, VerificationCode = Code };
        const string master = "master@example.test";
        int buyerId = await users.CreateUserAsync(Account(1), "unused");

        await Assert.ThrowsAsync<ArgumentException>(() => service.AuthorizeAdminAsync(authorization));
        await service.RegisterAdminAsync(request, master);
        await Assert.ThrowsAsync<VerificationCodeRateLimitException>(() => service.RegisterAdminAsync(request, master));
        var pending = Assert.Single(await service.GetAdminsAsync(), admin => admin.Email == request.Email);
        Assert.False(pending.IsVerified);
        await service.AuthorizeAdminAsync(authorization);
        Assert.True(Assert.Single(await service.GetAdminsAsync(), admin => admin.Id == pending.Id).IsVerified);
        await Assert.ThrowsAsync<ArgumentException>(() => service.AuthorizeAdminAsync(authorization));

        await Assert.ThrowsAsync<ArgumentException>(() => service.RegisterAdminAsync(request, master));
        await Assert.ThrowsAsync<ArgumentException>(() => service.DeleteAdminAsync(0));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.DeleteAdminAsync(buyerId));
        await service.DeleteAdminAsync(pending.Id);
        Assert.DoesNotContain(await service.GetAdminsAsync(), admin => admin.Id == pending.Id);
        Assert.NotNull(await context.Users.FindAsync(buyerId));
    }
}
