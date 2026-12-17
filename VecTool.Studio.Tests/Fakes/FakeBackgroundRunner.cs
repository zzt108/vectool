using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Tests.Fakes;

/// <summary>Runs work at once on the calling thread, or queues it when <see cref="Immediate"/> is false.</summary>
internal sealed class FakeBackgroundRunner : IBackgroundRunner
{
    private readonly Queue<Action> _queue = new();

    public bool Immediate { get; set; } = true;

    public int RunCount { get; private set; }

    public int Pending => _queue.Count;

    public void Run(Action work)
    {
        RunCount++;
        if (Immediate)
        {
            work();
        }
        else
        {
            _queue.Enqueue(work);
        }
    }

    public void RunAll()
    {
        while (_queue.TryDequeue(out var work))
        {
            work();
        }
    }
}
