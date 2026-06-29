using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IISHF.Core.Infrastructure
{
    /// <summary>
    /// Hosted service that processes background work items from the queue.
    /// Runs a single worker — this ensures Umbraco write operations are
    /// serialised and never contend with each other for DB locks.
    /// Each work item gets its own DI scope so scoped services (IContentService
    /// etc.) are resolved fresh and disposed cleanly after each item.
    /// </summary>
    public class QueuedHostedService : BackgroundService
    {
        private readonly IBackgroundTaskQueue _taskQueue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<QueuedHostedService> _logger;

        public QueuedHostedService(
            IBackgroundTaskQueue taskQueue,
            IServiceScopeFactory scopeFactory,
            ILogger<QueuedHostedService> logger)
        {
            _taskQueue = taskQueue;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Background task queue worker started");

            while (!stoppingToken.IsCancellationRequested)
            {
                var workItem = await _taskQueue.DequeueAsync(stoppingToken);

                if (workItem == null) continue;

                try
                {
                    // Each work item gets its own scope — scoped services inside
                    // the lambda are resolved from this scope, not the HTTP request scope
                    using var scope = _scopeFactory.CreateScope();
                    await workItem(scope.ServiceProvider, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred executing background work item");
                }
            }

            _logger.LogInformation("Background task queue worker stopped");
        }
    }
}
