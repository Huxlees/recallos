namespace RecallOS.Api.Features;

public sealed class WorkerStatus(TimeProvider clock, bool enabled)
{
    private long lastSuccess = -1;
    private int failed;
    public long? LastSuccessfulCycleAt
    {
        get
        {
            var time = Interlocked.Read(ref lastSuccess);
            return time < 0 ? null : time;
        }
    }
    public bool IsHealthy => enabled && Volatile.Read(ref failed) == 0 && LastSuccessfulCycleAt is long last &&
        clock.GetUtcNow().ToUnixTimeMilliseconds() - last <= 90_000;
    public string Status => !enabled ? "disabled" : IsHealthy ? "healthy"
        : LastSuccessfulCycleAt is null && Volatile.Read(ref failed) == 0 ? "starting" : "degraded";

    public void Succeeded()
    {
        Interlocked.Exchange(ref lastSuccess, clock.GetUtcNow().ToUnixTimeMilliseconds());
        Volatile.Write(ref failed, 0);
    }

    public void Failed() => Volatile.Write(ref failed, 1);
}

public sealed class RecoveryWorker(IServiceScopeFactory scopes, WorkerStatus status, ILogger<RecoveryWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<RecoveryService>();
                var count = await service.RunDueAsync(null, 50, stoppingToken);
                status.Succeeded();
                if (count > 0)
                    logger.LogInformation("Recovery cycle processed {Count} cases", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                status.Failed();
                logger.LogError("Recovery cycle failed with {Type}; the next cycle will retry pending work", error.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
