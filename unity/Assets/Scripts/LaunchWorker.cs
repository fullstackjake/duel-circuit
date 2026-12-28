using System;
using System.Threading;
using System.Threading.Tasks;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-198: a launch job on its own background thread, not the thread pool: a reader's wait (<c>Task.Result</c>) can never
    /// run it inline on the main thread, and a busy pool can't hold it back. Its exception comes back through the task. The title
    /// wall's HD pictures use it too, while the wall fills (JAK-199).
    /// </summary>
    internal static class LaunchWorker
    {
        public static Task<T> Start<T>(string name, Func<T> work)
        {
            var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try { done.SetResult(work()); }
                catch (Exception e) { done.SetException(e); }
            }) { IsBackground = true, Name = name };
            thread.Start();
            return done.Task;
        }
    }
}
