using System.Threading.Channels;

namespace IISHF.Core.Infrastructure
{
    public interface IBackgroundTaskQueue
    {
        /// <summary>
        /// Enqueues a work item. The work item receives a fresh DI scope and a
        /// cancellation token. Captured data must be plain C# objects — never
        /// capture scoped services directly as they will be disposed by the time
        /// the background worker runs.
        /// </summary>
        void QueueBackgroundWorkItem(Func<IServiceProvider, CancellationToken, Task> workItem);

        Task<Func<IServiceProvider, CancellationToken, Task>> DequeueAsync(CancellationToken cancellationToken);
    }

    public class BackgroundTaskQueue : IBackgroundTaskQueue
    {
        private readonly Channel<Func<IServiceProvider, CancellationToken, Task>> _queue;

        public BackgroundTaskQueue(int capacity = 500)
        {
            // BoundedChannelFullMode.Wait means the caller will wait if the queue is full
            // rather than dropping items — appropriate for score/ranking updates
            _queue = Channel.CreateBounded<Func<IServiceProvider, CancellationToken, Task>>(
                new BoundedChannelOptions(capacity)
                {
                    FullMode = BoundedChannelFullMode.Wait
                });
        }

        public void QueueBackgroundWorkItem(Func<IServiceProvider, CancellationToken, Task> workItem)
        {
            ArgumentNullException.ThrowIfNull(workItem);
            _queue.Writer.TryWrite(workItem);
        }

        public async Task<Func<IServiceProvider, CancellationToken, Task>> DequeueAsync(CancellationToken cancellationToken)
        {
            await _queue.Reader.WaitToReadAsync(cancellationToken);
            _queue.Reader.TryRead(out var workItem);
            return workItem;
        }
    }
}
