using Tequio.Domain.Dtos;
using Tequio.Domain.Services;
using Tequio.Infrastructure.Repositories;
using Xunit;

namespace Tequio.Tests.Repositories;

/// <summary>Exercises the delivery catalog against the isolated SQL schema.</summary>
[Collection("DatabaseCollection")]
public class DeliveryPointRepositoryTest(DatabaseFixture fixture)
{
    private static SaveDeliveryPointDto NewPoint() => new()
    {
        Name = $"Mercado {Guid.NewGuid():N}",
        Street = "Juárez",
        Number = "14",
        Neighborhood = "Centro",
        City = "Xalapa",
        ZipCode = "91000",
        BusinessHours = "09:00 - 18:00",
        Latitude = 19.54321098m,
        Longitude = -96.91234567m
    };

    [Fact]
    public async Task TestSaveWithUpdatedAddressShouldPreserveIdentityAndCoordinates()
    {
        await using var context = fixture.CreateDbContext();
        var repository = new DeliveryPointRepository(context);
        var point = NewPoint();
        int id = await repository.SaveAsync(null, point);
        Assert.Null((await repository.GetAsync(id)).References);

        point.References = "Frente al mercado";
        point.Number = "18";
        await repository.SaveAsync(id, point);

        var updated = await repository.GetAsync(id);
        Assert.Equal((id, point.Number, point.References), (updated.Id, updated.Number, updated.References));
        Assert.Equal((point.Latitude, point.Longitude), (updated.Latitude, updated.Longitude));
        Assert.True(updated.IsActive);
        var page = await repository.ListAsync(1, 100);
        Assert.True(page.TotalCount >= page.Items.Count);
        Assert.NotEmpty(page.Items);
        await repository.SetStatusAsync(id, false);
        Assert.False((await repository.GetAsync(id)).IsActive);
    }

    [Fact]
    public async Task TestSaveWithDuplicatePointShouldKeepOriginal()
    {
        await using var context = fixture.CreateDbContext();
        var repository = new DeliveryPointRepository(context);
        var point = NewPoint();
        int id = await repository.SaveAsync(null, point);

        await Assert.ThrowsAsync<DeliveryPointConflictException>(() => repository.SaveAsync(null, point));

        Assert.Equal(point.Name, (await repository.GetAsync(id)).Name);
    }

    [Fact]
    public async Task TestGetWithMissingPointShouldReportNotFound()
    {
        await using var context = fixture.CreateDbContext();
        var repository = new DeliveryPointRepository(context);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => repository.GetAsync(int.MaxValue));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => repository.SetStatusAsync(int.MaxValue, false));
    }
}
