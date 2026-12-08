using Microsoft.EntityFrameworkCore;
using Tequio.Infrastructure.Models;

namespace Tequio.Api.Workers;

/// <summary>Evaluates eligible batches through the same transactional procedure used by manual closing.</summary>
public sealed class BatchClosingWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<BatchClosingWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<TequioDbContext>();
                await database.Database.ExecuteSqlRawAsync(
                    "EXEC dbo.USP_EvaluateBatchClosing", stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Error al evaluar el cierre periódico de lotes.");
            }
        }
    }
}
