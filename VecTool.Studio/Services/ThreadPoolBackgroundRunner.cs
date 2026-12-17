using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

/// <summary><see cref="IBackgroundRunner"/> on the thread pool.</summary>
public sealed class ThreadPoolBackgroundRunner : IBackgroundRunner
{
    public void Run(Action work)
    {
        // The caller's ExecutionContext (its LogCtx scope) must not flow into the worker's log lines.
        using (ExecutionContext.SuppressFlow())
        {
            _ = Task.Run(work);
        }
    }
}
