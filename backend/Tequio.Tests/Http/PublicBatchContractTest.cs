using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Http;

[Collection("DatabaseCollection")]
public class PublicBatchContractTest(DatabaseFixture fixture)
{
    [Fact]
    public async Task TestPublishWithClosedPackagesShouldExposeOnlyMatchingActiveBatches()
    {
        await using var context = fixture.CreateDbContext();
        var (_, seed, _) = await BatchRepositoryTest.SeedCheckoutAsync(context, 5, 4);
        await using var root = new WebApplicationFactory<Program>();
        await using var app = new HostPolicyTest(fixture).Configure(root, true);
        using var scope = app.Services.CreateScope();
        using var client = app.CreateClient();
        var jwt = scope.ServiceProvider.GetRequiredService<IJwtProvider>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            jwt.GenerateToken(seed.ProducerId.ToString(), "2"));
        const string route = "/api/v1/batches";
        var request = new
        {
            seed.BaseProductId, seed.DeliveryPointId, batchName = $"Cosecha {Guid.NewGuid():N}",
            description = "Paquetes de temporada", minimumGoal = 3, deadline = DateTime.UtcNow.AddDays(7),
            packages = new[] { new { packageName = "Bolsa", content = "500 g", price = 10, availableQuantity = 4 } }
        };
        foreach (var invalid in new[] { request with { packages = [] }, request with { minimumGoal = 0 },
            request with { deadline = DateTime.UtcNow.AddDays(-1) } })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(route, invalid)).StatusCode);
        }

        using var created = await client.PostAsJsonAsync(route, request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        int id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("batchId").GetInt32();
        client.DefaultRequestHeaders.Authorization = null;
        var detail = (await client.GetFromJsonAsync<BatchDetailResponseDto>($"{route}/{id}"))!;
        Assert.Equal(0m, detail.GoalPercentage);
        Assert.Equal("Active", detail.Status);
        string search = $"{route}?categoryId={detail.CategoryId}&deliveryPointId={detail.DeliveryPointId}&search=";
        var match = await client.GetFromJsonAsync<BatchPageResponseDto>(search + Uri.EscapeDataString(request.batchName));
        Assert.Equal(id, Assert.Single(match!.Items).BatchId);
        var literal = await client.GetFromJsonAsync<BatchPageResponseDto>(search + Uri.EscapeDataString("x' OR '1'='1"));
        Assert.Empty(literal!.Items);
    }
}
