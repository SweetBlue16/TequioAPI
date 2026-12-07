using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Tequio.Domain.VerificationCodes;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Tequio.Domain.Services;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Http;

[Collection("DatabaseCollection")]
public class HostPolicyTest(DatabaseFixture fixture)
{
    private const string Origin = "https://client.example.test";

    internal WebApplicationFactory<Program> Configure(WebApplicationFactory<Program> root, bool indexed)
    {
        return root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services => services.AddSingleton(
                Moq.Mock.Of<IVerificationCodeGenerator>(generator => generator.GenerateCode() == "053128")));
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:TequioDatabase", fixture.ConnectionString);
            builder.UseSetting("Jwt:Key", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
            builder.UseSetting("Jwt:Issuer", "PolicyTest");
            builder.UseSetting("Jwt:Audience", "PolicyClient");
            builder.UseSetting("MasterAdmin:Email", "policy@example.invalid");
            builder.UseSetting("MasterAdmin:Password", Guid.NewGuid().ToString("N"));
            builder.UseSetting(indexed ? "AllowedOrigins:0" : "AllowedOrigins", Origin + "/");
            builder.ConfigureServices(services => services.AddSingleton(Moq.Mock.Of<Tequio.Domain.Email.IEmailService>()));
            builder.UseSetting("Cloudinary:CloudName", "local-test");
            builder.UseSetting("Cloudinary:ApiKey", "test");
            builder.UseSetting("Cloudinary:ApiSecret", "unused");
            builder.UseSetting("Swagger:Enabled", "true");
            builder.UseSetting("Stripe:SecretKey", indexed ? "sk_test_local" : "");
            builder.UseSetting("Logging:LogLevel:Tequio", "Information");
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TestRegisterWithPublicRoleShouldActivateUniqueIdentityAndLimitProfileChanges(int roleId)
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var host = Configure(root, true);
        using var client = host.CreateClient();
        await using var db = fixture.CreateDbContext();
        var other = await BatchRepositoryTest.SeedUserAsync(db, 1, true);
        var originalName = other.FirstName;
        var email = $"{Guid.NewGuid():N}@example.test";
        const string password = "FixtureOnly9!";
        var request = new { email, password, roleId, firstName = "Ana", paternalLastName = "Sol", birthDate = "1990-03-15" };
        const string auth = "/api/v1/auth/";
        using var created = await client.PostAsJsonAsync(auth + "register", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var duplicate = await client.PostAsJsonAsync(auth + "register", request);
        Assert.Contains(duplicate.StatusCode, new[] { HttpStatusCode.BadRequest, HttpStatusCode.Conflict });
        using var verified = await client.PostAsJsonAsync(auth + "verify", new { email, verificationCode = "053128" });
        Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
        var account = await db.Users.SingleAsync(row => row.Email == email);
        Assert.True(account.IsVerified);
        Assert.Equal(roleId, account.RoleId);

        using var invalid = await client.PostAsJsonAsync(auth + "login", new { email, password = "Invalid9!" });
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        Assert.False((await invalid.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("token", out _));
        using var login = await client.PostAsJsonAsync(auth + "login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        string token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        var claims = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal(account.Id.ToString(), claims.Subject);
        Assert.Equal(roleId.ToString(), claims.Claims.Single(claim => claim.Type == "roleId").Value);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        const string profile = "/api/v1/users/me";
        var edit = new { firstName = "Luz", request.paternalLastName, request.birthDate,
            phoneNumber = "invalid", id = other.Id, email = "other@example.test", roleId = 4 };
        using var rejected = await client.PutAsJsonAsync(profile, edit);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await db.Entry(account).ReloadAsync();
        Assert.Equal("Ana", account.FirstName);
        using var saved = await client.PutAsJsonAsync(profile, edit with { phoneNumber = "2281234567" });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        await db.Entry(account).ReloadAsync();
        await db.Entry(other).ReloadAsync();
        Assert.Equal(originalName, other.FirstName);
        Assert.Equal(("Luz", email, roleId, "2281234567"), (account.FirstName, account.Email, account.RoleId, account.PhoneNumber));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TestHostWithConfiguredOriginsShouldLimitCorsAndProtectAdminDirectory(bool indexed)
    {
        const string origin = Origin;
        await using var root = new WebApplicationFactory<Program>();
        await using var host = Configure(root, indexed);
        using var client = host.CreateClient();
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        Assert.IsType<Tequio.Infrastructure.Services.CloudinaryStorageService>(services.GetRequiredService<IStorageService>());
        if (indexed)
            Assert.NotNull(services.GetRequiredService<IStripePaymentService>());
        else
            Assert.Throws<InvalidOperationException>(() => services.GetRequiredService<IStripePaymentService>());

        using var schema = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        Assert.True(schema.RootElement.GetProperty("paths").TryGetProperty("/api/v1/orders", out _));
        const string directory = "/api/v1/auth/admins";
        client.DefaultRequestHeaders.Add("Origin", "https://other.example.test");
        using var anonymous = await client.GetAsync(directory);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.False(anonymous.Headers.Contains("Access-Control-Allow-Origin"));
        var jwt = services.GetRequiredService<IJwtProvider>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateToken("1", "1"));
        using var buyer = await client.GetAsync(directory);
        Assert.Equal(HttpStatusCode.Forbidden, buyer.StatusCode);

        await using var context = fixture.CreateDbContext();
        var admin = await BatchRepositoryTest.SeedUserAsync(context, roleId: 3, isVerified: true);
        var handler = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler();
        var valid = handler.ReadJwtToken(jwt.GenerateToken("1", "4"));
        var expired = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            valid.Issuer, valid.Audiences.Single(),
            valid.Claims.Where(claim => claim.Type is not ("exp" or "nbf" or "iat" or "iss" or "aud")),
            DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1),
            services.GetRequiredService<JwtSigningKey>().CreateCredentials());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", handler.WriteToken(expired));
        using var rejected = await client.DeleteAsync($"{directory}/{admin.Id}");
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);

        client.DefaultRequestHeaders.Remove("Origin");
        client.DefaultRequestHeaders.Add("Origin", origin);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt.GenerateToken("1", "4"));
        using var allowed = await client.GetAsync(directory);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(origin, Assert.Single(allowed.Headers.GetValues("Access-Control-Allow-Origin")));
        string body = await allowed.Content.ReadAsStringAsync();
        Assert.Contains(admin.Email, body);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        using var deleted = await client.DeleteAsync($"{directory}/{admin.Id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.DoesNotContain(admin.Email, await client.GetStringAsync(directory));
    }
}
