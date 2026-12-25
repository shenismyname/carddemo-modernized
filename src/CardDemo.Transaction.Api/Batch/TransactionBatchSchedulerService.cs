using Microsoft.Extensions.Options;

namespace CardDemo.Transaction.Api.Batch;

public sealed class TransactionBatchSchedulerService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<TransactionBatchOptions> options,
    ILogger<TransactionBatchSchedulerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = options.Value;
        if (!opts.EnableScheduledExecution)
        {
            logger.LogInformation("Scheduled Transaction batch workers are disabled by configuration.");
            return;
        }

        var interval = TimeSpan.FromSeconds(Math.Max(5, opts.PollIntervalSeconds));
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var utcNow = timeProvider.GetUtcNow();

                if (utcNow.Hour >= opts.DailyPostingHourUtc)
                {
                    var runDate = DateOnly.FromDateTime(utcNow.UtcDateTime.AddDays(-1));
                    using var scope = scopeFactory.CreateScope();
                    var postingJob = scope.ServiceProvider.GetRequiredService<DailyPostingJob>();
                    await postingJob.RunAsync(runDate, stoppingToken);
                }

                if (utcNow.Day >= opts.MonthlyInterestDayOfMonth &&
                    utcNow.Hour >= opts.MonthlyInterestHourUtc)
                {
                    var prevMonth = utcNow.UtcDateTime.AddMonths(-1);
                    var period = $"{prevMonth.Year:D4}-{prevMonth.Month:D2}";
                    using var scope = scopeFactory.CreateScope();
                    var interestJob = scope.ServiceProvider.GetRequiredService<InterestCalculationJob>();
                    await interestJob.RunAsync(period, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error executing scheduled Transaction batch worker cycle.");
            }
        }
    }
}
