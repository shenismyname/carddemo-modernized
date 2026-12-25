using Microsoft.Extensions.Options;

namespace CardDemo.Reporting.Api.Batch;

public sealed class ReportingBatchSchedulerService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<ReportingBatchOptions> options,
    ILogger<ReportingBatchSchedulerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = options.Value;
        if (!opts.EnableScheduledExecution)
        {
            logger.LogInformation("Scheduled Reporting batch workers are disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(5, opts.PollIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var utcNow = timeProvider.GetUtcNow();
                if (utcNow.Day >= opts.MonthlyStatementDayOfMonth &&
                    utcNow.Hour >= opts.MonthlyStatementHourUtc)
                {
                    var prevMonth = utcNow.UtcDateTime.AddMonths(-1);
                    var period = $"{prevMonth.Year:D4}-{prevMonth.Month:D2}";
                    using var scope = scopeFactory.CreateScope();
                    var statementJob = scope.ServiceProvider.GetRequiredService<StatementGenerationJob>();
                    await statementJob.RunAsync(period, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error executing scheduled Reporting batch worker cycle.");
            }
        }
    }
}
