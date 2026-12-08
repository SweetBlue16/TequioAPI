namespace Tequio.Api.Workers;

/// <summary>Drains the persistent mail queue using a fresh dependency scope per delivery.</summary>
public sealed class EmailOutboxWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<EmailOutboxWorker> logger) : BackgroundService
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                if (await scope.ServiceProvider.GetRequiredService<EmailDispatcher>().DispatchAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("No se pudo procesar la cola de correo. Se volverá a intentar.");
            }
            await Task.Delay(TimeSpan.FromSeconds(5), clock, stoppingToken);
        }
    }
}
