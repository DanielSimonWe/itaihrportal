using Itaihr.Core.Catalog;
using Itaihr.Core.Services;

namespace Itaihr.Worker;

public class Worker(IServiceScopeFactory scopes, ILogger<Worker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var owner = $"{Environment.MachineName}:{Environment.ProcessId}";
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var queue = scope.ServiceProvider.GetRequiredService<JobQueueService>();
                var review = scope.ServiceProvider.GetRequiredService<ImportReviewService>();
                var jobs = scope.ServiceProvider.GetRequiredService<JobReviewAgent>();
                var search = scope.ServiceProvider.GetRequiredService<JobSearchAgent>();
                var cleanup = scope.ServiceProvider.GetRequiredService<CatalogCleanupAgent>();
                var digest = scope.ServiceProvider.GetRequiredService<AdminActivityDigestService>();
                await digest.RunAsync(stoppingToken);
                await queue.EnsureQueuedAsync("import-review", stoppingToken);
                await queue.EnsureQueuedAsync("search-dach", stoppingToken);
                await queue.EnsureQueuedAsync("search-europe", stoppingToken);
                await queue.EnsureQueuedAsync("cleanup", stoppingToken);
                while (!stoppingToken.IsCancellationRequested)
                {
                    var item = await queue.ClaimAsync(owner, stoppingToken);
                    if (item is null) break;
                    try
                    {
                        if (item.Kind is "cleanup" or "expire-jobs")
                        {
                            var run = await cleanup.RunAsync(manual: false, stoppingToken);
                            logger.LogInformation("Aufräumen: {Message}", run.Message);
                        }
                        else if (item.Kind == "search-dach")
                        {
                            var run = await search.RunDachAsync(stoppingToken);
                            logger.LogInformation("DACH-Suche: {Created} neue Stellen.", run.Created);
                        }
                        else if (item.Kind == "search-europe")
                        {
                            var run = await search.RunEuropeAsync(stoppingToken);
                            logger.LogInformation("Europa-Suche: {Created} neue Stellen.", run.Created);
                        }
                        else
                        {
                            var flagged = await review.ReviewPendingAsync(stoppingToken);
                            var jobReview = await jobs.ReviewAsync(stoppingToken);
                            logger.LogInformation("Importprüfung abgeschlossen, unsicher: {Count}", flagged + jobReview.Flagged);
                        }
                        await queue.CompleteAsync(item, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        await queue.FailAsync(item, ex.Message, stoppingToken);
                        logger.LogError(ex, "Worker-Auftrag {Kind} fehlgeschlagen.", item.Kind);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Worker-Lauf fehlgeschlagen.");
            }

            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
        }
    }
}
