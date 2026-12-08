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

    [Fact]
    public async Task TestVerifyWithExhaustedChallengeShouldRejectUntilFreshCodeIsIssued()
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var host = Configure(root, true);
        using var client = host.CreateClient();
        await using var db = fixture.CreateDbContext();
        string email = $"{Guid.NewGuid():N}@example.test";
        const string auth = "/api/v1/auth/";
        using var created = await client.PostAsJsonAsync(auth + "register", new
        {
            email, password = "FixtureOnly9!", roleId = 1, firstName = "Ana",
            paternalLastName = "Sol", birthDate = "1990-03-15"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var user = await db.Users.AsNoTracking().SingleAsync(row => row.Email == email);

        foreach (var expected in new[] { HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity })
        {
            using var rejected = await client.PostAsJsonAsync(auth + "verify", new { email, verificationCode = "999999" });
            Assert.Equal(expected, rejected.StatusCode);
        }
        using var premature = await client.PostAsJsonAsync(auth + "resend-verification-code", new { email });
        Assert.Equal(HttpStatusCode.TooManyRequests, premature.StatusCode);
        using var consumed = await client.PostAsJsonAsync(auth + "verify", new { email, verificationCode = "053128" });
        Assert.Equal(HttpStatusCode.BadRequest, consumed.StatusCode);
        Assert.False((await db.Users.AsNoTracking().SingleAsync(row => row.Id == user.Id)).IsVerified);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.VerificationCode SET CreationDate = DATEADD(MINUTE,-16,GETDATE()), ExpirationDate = DATEADD(MINUTE,-1,GETDATE()) WHERE UserId = {user.Id}");
        using var resent = await client.PostAsJsonAsync(auth + "resend-verification-code", new { email });
        Assert.Equal(HttpStatusCode.OK, resent.StatusCode);
        using var accepted = await client.PostAsJsonAsync(auth + "verify", new { email, verificationCode = "053128" });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.True((await db.Users.AsNoTracking().SingleAsync(row => row.Id == user.Id)).IsVerified);
    }

    [Fact]
    public async Task TestMasterLoginWithValidCredentialsShouldRequireSingleUseChallenge()
    {
        await using var root = new WebApplicationFactory<Program>();
        await using var host = Configure(root, true);
        using var client = host.CreateClient();
        await using var database = fixture.CreateDbContext();
        var master = await BatchRepositoryTest.SeedUserAsync(database, 4, true);
        string password = Guid.NewGuid().ToString("N") + "Aa!";
        master.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        await database.SaveChangesAsync();
        const string login = "/api/v1/auth/login";

        using var first = await client.PostAsJsonAsync(login, new { master.Email, password });
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var body = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.TryGetProperty("token", out _));
        Guid challengeId = body.GetProperty("challengeId").GetGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/metrics/admin")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync(login, new { master.Email, password })).StatusCode);
        using var wrong = await client.PostAsJsonAsync(login, new { master.Email, password, challengeId, verificationCode = "999999" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        var answer = new { master.Email, password, challengeId, verificationCode = "053128" };
        using var completed = await client.PostAsJsonAsync(login, answer);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var session = await completed.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("token").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/metrics/admin")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(login, answer)).StatusCode);
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE dbo.VerificationCode SET CreationDate=DATEADD(MINUTE,-18,GETDATE()), ExpirationDate=DATEADD(MINUTE,-3,GETDATE()) WHERE UserId={master.Id}");
        using var second = await client.PostAsJsonAsync(login, new { master.Email, password });
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        var replacement = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("challengeId").GetGuid();
        Assert.NotEqual(challengeId, replacement);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(login, answer)).StatusCode);
        var incorrect = new { master.Email, password, challengeId = replacement, verificationCode = "000000" };
        foreach (var expected in new[] { HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity })
        {
            Assert.Equal(expected, (await client.PostAsJsonAsync(login, incorrect)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync(login, new { master.Email, password })).StatusCode);

    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TestProductUpdateWithImmutableCatalogShouldKeepStoredFieldsAndOwnership(bool ownProduct)
    {
        await using var database = fixture.CreateDbContext();
        var (_, batch, _) = await BatchRepositoryTest.SeedCheckoutAsync(database, 7, 3);
        var product = await database.BaseProducts.AsNoTracking().SingleAsync(row => row.Id == batch.BaseProductId);
        int actor = ownProduct ? batch.ProducerId : (await BatchRepositoryTest.SeedUserAsync(database, 2, true)).Id;
        await using var root = new WebApplicationFactory<Program>();
        await using var host = Configure(root, true);
        using var client = host.CreateClient();
        using var scope = host.Services.CreateScope();
        string token = scope.ServiceProvider.GetRequiredService<IJwtProvider>().GenerateToken(actor.ToString(), "2");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var edit = new { shortDescription = "Descripción modificada", imageUrl = "https://example.invalid/photo.png" };

        using var response = await client.PutAsJsonAsync($"/api/v1/products/{product.Id}", edit);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var saved = await database.BaseProducts.AsNoTracking().SingleAsync(row => row.Id == product.Id);
        Assert.Equal(product.ShortDescription, saved.ShortDescription);
        Assert.Equal(product.ImageUrl, saved.ImageUrl);
        Assert.Equal(product.ProducerId, saved.ProducerId);
        Assert.Equal(product.Id, (await database.Batches.AsNoTracking().SingleAsync(row => row.Id == batch.Id)).BaseProductId);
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
