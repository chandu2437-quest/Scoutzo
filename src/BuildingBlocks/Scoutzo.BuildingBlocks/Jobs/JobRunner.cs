using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Scoutzo.BuildingBlocks.Jobs;

/// <summary>Configuration section <c>Worker</c>.</summary>
public sealed class JobRunnerOptions
{
    public const string Section = "Worker";

    /// <summary>Run every job once, then stop the process (Azure: a scheduled Container Apps Job). Set by <c>--once</c>.</summary>
    public bool Once { get; set; }

    /// <summary>Minutes between runs when not <see cref="Once"/> (local development).</summary>
    public int IntervalMinutes { get; set; } = 5;
}

/// <summary>
/// Runs every module's <see cref="IScheduledJob"/>, each in its own scope; one failing job doesn't stop the others. With
/// <c>Once</c> the process exits afterwards (exit code 1 when a job failed, so the platform records the failure).
/// </summary>
public sealed class JobRunner(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime, IConfiguration configuration, ILogger<JobRunner> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = configuration.GetSection(JobRunnerOptions.Section).Get<JobRunnerOptions>() ?? new JobRunnerOptions();
        do
        {
            var failed = await RunAllAsync(stoppingToken);
            if (options.Once)
            {
                Environment.ExitCode = failed ? 1 : 0;
                lifetime.StopApplication();
                return;
            }

            await Task.Delay(TimeSpan.FromMinutes(Math.Max(1, options.IntervalMinutes)), stoppingToken);
        }
        while (!stoppingToken.IsCancellationRequested);
    }

    private async Task<bool> RunAllAsync(CancellationToken cancellationToken)
    {
        var failed = false;
        await using var scope = scopes.CreateAsyncScope();
        foreach (var job in scope.ServiceProvider.GetServices<IScheduledJob>())
        {
            try
            {
                await job.RunAsync(cancellationToken);
                logger.LogInformation("Job {Job} finished", job.Name);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed = true;
                logger.LogError(ex, "Job {Job} failed", job.Name);
            }
        }

        return failed;
    }
}
