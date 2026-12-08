using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Tequio.Api.Workers;
using Tequio.Infrastructure.Models;
using Tequio.Tests.Repositories;
using Xunit;

namespace Tequio.Tests.Batches;

[Collection("DatabaseCollection")]
public sealed class BatchClosingWorkerTest(DatabaseFixture fixture)
{
    [Fact]
    public async Task TestScheduleWithExpiredBatchShouldPersistClosureAndKeepFutureBatchOpen()
    {
        await using var database = fixture.CreateDbContext();
        var (_, expired, _) = await BatchRepositoryTest.SeedCheckoutAsync(database, -1, 3);
        var (_, future, _) = await BatchRepositoryTest.SeedCheckoutAsync(database, 7, 3);
        var observer = new ClosingObserver();
        var services = new ServiceCollection();
        services.AddDbContext<TequioDbContext>(options =>
            options.UseSqlServer(fixture.ConnectionString).AddInterceptors(observer));
        await using var provider = services.BuildServiceProvider();
        var tick = new TaskCompletionSource<Action>(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = new Mock<TimeProvider>();
        clock.Setup(value => value.CreateTimer(It.IsAny<TimerCallback>(), It.IsAny<object>(),
                TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1)))
            .Returns((TimerCallback callback, object? state, TimeSpan due, TimeSpan period) =>
            {
                tick.SetResult(() => callback(state));
                return Mock.Of<ITimer>();
            });
        using var worker = new BatchClosingWorker(provider.GetRequiredService<IServiceScopeFactory>(),
            clock.Object, NullLogger<BatchClosingWorker>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        await worker.StartAsync(timeout.Token);
        try
        {
            var advanceMinute = await tick.Task.WaitAsync(timeout.Token);
            advanceMinute();
            await observer.Executed.Task.WaitAsync(timeout.Token);
            await database.Entry(expired).ReloadAsync(timeout.Token);
            await database.Entry(future).ReloadAsync(timeout.Token);

            Assert.Equal("Cancelled", expired.Status);
            Assert.Equal("Active", future.Status);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private sealed class ClosingObserver : DbCommandInterceptor
    {
        public TaskCompletionSource Executed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            int result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText == "EXEC dbo.USP_EvaluateBatchClosing")
            {
                Executed.TrySetResult();
            }
            return ValueTask.FromResult(result);
        }
    }
}
