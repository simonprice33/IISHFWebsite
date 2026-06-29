using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services;

namespace IISHF.Core.Infrastructure
{
    /// <summary>
    /// In Development only, rebuilds the Umbraco NuCache from the database on every
    /// startup. This ensures the published content cache is always in sync with the
    /// database — particularly useful after a production database restore for local
    /// testing where the on-disk NuCache files would otherwise be stale.
    ///
    /// Production is unaffected — the file cache is used as normal for fast startups.
    /// </summary>
    public class NuCacheRebuildComposer : IComposer
    {
        public void Compose(IUmbracoBuilder builder)
        {
            builder.Services.AddHostedService<NuCacheRebuildService>();
        }
    }

    public class NuCacheRebuildService : IHostedService
    {
        private readonly IPublishedSnapshotService _publishedSnapshotService;
        private readonly IHostEnvironment _env;
        private readonly ILogger<NuCacheRebuildService> _logger;

        public NuCacheRebuildService(
            IPublishedSnapshotService publishedSnapshotService,
            IHostEnvironment env,
            ILogger<NuCacheRebuildService> logger)
        {
            _publishedSnapshotService = publishedSnapshotService;
            _env = env;
            _logger = logger;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (_env.IsDevelopment())
            {
                _logger.LogInformation("Development environment — rebuilding NuCache from database to ensure cache is in sync with restored data");
                _publishedSnapshotService.Rebuild();
                _logger.LogInformation("NuCache rebuild complete");
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
